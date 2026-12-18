using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.SystemEvents;
using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Features.Tv.Artwork.Events;
using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tests.Tv.Artwork;

public class FeaturedArtworkGenerationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    #region Sample

    [Fact]
    public void Should_Return_Every_Distinct_Cover_When_Fewer_Than_Max()
    {
        var sample = FeaturedArtworkGeneration.Sample(["a.jpg", "b.jpg", "a.jpg", "c.jpg"], new Random(1));

        Assert.Equal(["a.jpg", "b.jpg", "c.jpg"], sample.Order());
    }

    [Fact]
    public void Should_Cap_At_Max_Distinct_Covers_When_Library_Has_More()
    {
        var covers = Covers(FeaturedArtworkGeneration.MaxCovers + 10);

        var sample = FeaturedArtworkGeneration.Sample(covers, new Random(1));

        Assert.Equal(FeaturedArtworkGeneration.MaxCovers, sample.Length);
        Assert.Equal(sample.Length, sample.Distinct().Count());
        Assert.All(sample, cover => Assert.Contains(cover, covers));
    }

    [Fact]
    public void Should_Return_Empty_When_Library_Has_No_Covers()
    {
        var sample = FeaturedArtworkGeneration.Sample([], new Random(1));

        Assert.Empty(sample);
    }

    #endregion

    #region Generate

    [Fact]
    public async Task Should_Store_Sampled_Artwork_For_Season_When_Covers_Load()
    {
        FeaturedArtwork? stored = null;
        FeaturedArtworkUpdater updater = (artwork, _) =>
        {
            stored = artwork;
            return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
        };

        var result = await Generate(CoversGetter(Covers(3)), updater, new RecordingPostman());

        result.AssertOnSuccess(artwork =>
        {
            Assert.Equal(TestSeasons.Default, artwork.Season);
            Assert.Equal(Now, artwork.GeneratedAt);
            Assert.Equal(3, artwork.Covers.Length);
            Assert.Same(stored, artwork);
        });
    }

    [Fact]
    public async Task Should_Send_Completed_Admin_Event_When_Artwork_Is_Stored()
    {
        var postman = new RecordingPostman();

        var result = await Generate(CoversGetter(Covers(3)), SucceedingUpdater, postman);

        result.AssertSuccess();
        var stored = Assert.Single(postman.Events);
        Assert.Equal(EventType.Completed, stored.Type);
        Assert.Equal(EventTarget.Both, stored.Target);
        Assert.Equal(TargetConsumer.Admin(), stored.Consumer);
        Assert.Equal(nameof(FeaturedArtworkGenerated), stored.Payload.PayloadTypeName);
    }

    [Fact]
    public async Task Should_Fail_Without_Storing_When_Covers_Cannot_Be_Read()
    {
        var stored = false;
        FeaturedArtworkUpdater updater = (_, _) =>
        {
            stored = true;
            return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
        };
        SeasonCoversGetter failing = (_, _) =>
            Task.FromResult<Result<ImmutableArray<string>, StorageError>>(Failure());

        var result = await Generate(failing, updater, new RecordingPostman());

        result.AssertError();
        Assert.False(stored);
    }

    [Fact]
    public async Task Should_Send_Error_Admin_Event_When_Artwork_Cannot_Be_Stored()
    {
        FeaturedArtworkUpdater failing = (_, _) => Task.FromResult<Result<Unit, StorageError>>(Failure());
        var postman = new RecordingPostman();

        var result = await Generate(CoversGetter(Covers(3)), failing, postman);

        result.AssertError();
        var stored = Assert.Single(postman.Events);
        Assert.Equal(EventType.Error, stored.Type);
        Assert.Equal(EventTarget.Both, stored.Target);
        Assert.Equal(nameof(FeaturedArtworkFailed), stored.Payload.PayloadTypeName);
    }

    [Fact]
    public async Task Should_Fail_When_Completed_Event_Cannot_Be_Sent()
    {
        var postman = new RecordingPostman { FailFirstSend = true };

        var result = await Generate(CoversGetter(Covers(3)), SucceedingUpdater, postman);

        result.AssertError();
        var stored = Assert.Single(postman.Events);
        Assert.Equal(EventType.Error, stored.Type);
    }

    #endregion

    #region Test Helpers

    private static ImmutableArray<string> Covers(int count) =>
        [..Enumerable.Range(1, count).Select(i => $"images/cover-{i}.jpg")];

    private static SeasonCoversGetter CoversGetter(ImmutableArray<string> covers) =>
        (_, _) => Task.FromResult(Result<ImmutableArray<string>, StorageError>.Success(covers));

    private static Task<Result<FeaturedArtwork, FeaturedArtworkError>> Generate(SeasonCoversGetter coversGetter,
        FeaturedArtworkUpdater updater, RecordingPostman postman) =>
        FeaturedArtworkGeneration.Generate(TestSeasons.Default, coversGetter, updater, postman, new Random(1), Now,
            TestContext.Current.CancellationToken);

    private static FeaturedArtworkUpdater SucceedingUpdater =>
        (_, _) => Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));

    private static StorageError Failure() =>
        new StorageError.RequestFailed("table storage request", new InvalidOperationException("boom"));

    private sealed class RecordingPostman
    {
        private readonly List<DomainMessage> _sent = [];
        private bool _failed;

        public bool FailFirstSend { get; init; }

        public IEnumerable<SystemEvent> Events => _sent.OfType<SystemEvent>();

        private DomainCollectionSender Delegate => (messages, _) =>
        {
            if (FailFirstSend && !_failed)
            {
                _failed = true;
                return Task.FromResult<Result<Unit, DeliveryError>>(
                    new DeliveryError.NotDelivered([..messages], new InvalidOperationException("forced failure")));
            }

            _sent.AddRange(messages);
            return Task.FromResult(Result<Unit, DeliveryError>.Success(new Unit()));
        };

        public static implicit operator DomainCollectionSender(RecordingPostman postman) => postman.Delegate;
    }

    #endregion
}
