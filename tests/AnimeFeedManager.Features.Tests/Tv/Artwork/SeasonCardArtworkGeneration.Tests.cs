using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Infrastructure.Messaging;
using AnimeFeedManager.Features.Seasons.Storage;
using AnimeFeedManager.Features.SystemEvents;
using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Features.Tv.Artwork.Events;
using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tests.Tv.Artwork;

public class SeasonCardArtworkGenerationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    #region LatestPerSeason

    [Fact]
    public void Should_Keep_The_Newest_Year_Of_Each_Season_In_Season_Order()
    {
        var latest = SeasonCardArtworkGeneration.LatestPerSeason([
            At(Season.Fall(), 2025), At(Season.Winter(), 2024), At(Season.Fall(), 2026),
            At(Season.Spring(), 2026), At(Season.Winter(), 2026), At(Season.Summer(), 2025)
        ]);

        Assert.Equal([
            At(Season.Winter(), 2026), At(Season.Spring(), 2026),
            At(Season.Summer(), 2025), At(Season.Fall(), 2026)
        ], latest);
    }

    [Fact]
    public void Should_Return_Only_The_Season_Names_That_Exist_When_Some_Are_Missing()
    {
        var latest = SeasonCardArtworkGeneration.LatestPerSeason([
            At(Season.Fall(), 2025), At(Season.Fall(), 2026), At(Season.Summer(), 2026)
        ]);

        Assert.Equal([At(Season.Summer(), 2026), At(Season.Fall(), 2026)], latest);
    }

    [Fact]
    public void Should_Drop_The_Latest_Flag_When_Picking_A_Season()
    {
        var latest = SeasonCardArtworkGeneration.LatestPerSeason([
            new SeriesSeason(Season.Fall(), Year.FromNumber(2026), IsLatest: true)
        ]);

        Assert.False(Assert.Single(latest).IsLatest);
    }

    [Fact]
    public void Should_Return_Empty_When_There_Are_No_Seasons()
    {
        Assert.Empty(SeasonCardArtworkGeneration.LatestPerSeason([]));
    }

    #endregion

    #region Generate

    [Fact]
    public async Task Should_Store_Sampled_Covers_For_The_Latest_Year_Of_Each_Season_When_Reads_Succeed()
    {
        SeasonCardArtwork? stored = null;
        SeasonCardArtworkUpdater updater = (artwork, _) =>
        {
            stored = artwork;
            return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
        };
        var requested = new List<SeriesSeason>();
        SeasonCoversGetter coversGetter = (season, _) =>
        {
            lock (requested) requested.Add(season);
            return Task.FromResult(Result<ImmutableArray<string>, StorageError>.Success(Covers(season, 12)));
        };

        var result = await Generate(
            SeasonsGetter([At(Season.Fall(), 2025), At(Season.Fall(), 2026), At(Season.Spring(), 2026)]),
            coversGetter, updater, new RecordingPostman());

        result.AssertOnSuccess(artwork =>
        {
            Assert.Same(stored, artwork);
            Assert.Equal(Now, artwork.GeneratedAt);
            Assert.Equal([At(Season.Spring(), 2026), At(Season.Fall(), 2026)],
                artwork.Seasons.Select(entry => entry.Season));
            Assert.All(artwork.Seasons, entry =>
            {
                Assert.Equal(SeasonCardArtworkGeneration.CoversPerSeason, entry.Covers.Length);
                Assert.All(entry.Covers, cover => Assert.Contains(cover, Covers(entry.Season, 12)));
            });
        });
        Assert.Equal([At(Season.Spring(), 2026), At(Season.Fall(), 2026)], requested.OrderBy(season => season.Season));
    }

    [Fact]
    public async Task Should_Store_An_Empty_Entry_When_A_Season_Has_No_Covers()
    {
        SeasonCoversGetter coversGetter = (season, _) => Task.FromResult(
            Result<ImmutableArray<string>, StorageError>.Success(season.Season == Season.Fall() ? [] : Covers(season, 3)));

        var result = await Generate(
            SeasonsGetter([At(Season.Summer(), 2026), At(Season.Fall(), 2026)]),
            coversGetter, SucceedingUpdater, new RecordingPostman());

        result.AssertOnSuccess(artwork =>
        {
            Assert.Equal(3, artwork.Seasons.Single(entry => entry.Season.Season == Season.Summer()).Covers.Length);
            Assert.Empty(artwork.Seasons.Single(entry => entry.Season.Season == Season.Fall()).Covers);
        });
    }

    [Fact]
    public async Task Should_Store_No_Entries_When_There_Are_No_Seasons()
    {
        var result = await Generate(SeasonsGetter([]), CoversGetter(3), SucceedingUpdater, new RecordingPostman());

        result.AssertOnSuccess(artwork => Assert.Empty(artwork.Seasons));
    }

    [Fact]
    public async Task Should_Send_Completed_Admin_Event_When_Artwork_Is_Stored()
    {
        var postman = new RecordingPostman();

        var result = await Generate(SeasonsGetter([At(Season.Fall(), 2026)]), CoversGetter(3), SucceedingUpdater,
            postman);

        result.AssertSuccess();
        var stored = Assert.Single(postman.Events);
        Assert.Equal(EventType.Completed, stored.Type);
        Assert.Equal(EventTarget.Both, stored.Target);
        Assert.Equal(TargetConsumer.Admin(), stored.Consumer);
        Assert.Equal(nameof(SeasonCardArtworkGenerated), stored.Payload.PayloadTypeName);
    }

    [Fact]
    public async Task Should_Fail_Without_Storing_When_One_Season_Covers_Cannot_Be_Read()
    {
        var stored = false;
        SeasonCardArtworkUpdater updater = (_, _) =>
        {
            stored = true;
            return Task.FromResult(Result<Unit, StorageError>.Success(new Unit()));
        };
        SeasonCoversGetter coversGetter = (season, _) => Task.FromResult(season.Season == Season.Fall()
            ? Result<ImmutableArray<string>, StorageError>.Failure(Failure())
            : Result<ImmutableArray<string>, StorageError>.Success(Covers(season, 3)));
        var postman = new RecordingPostman();

        var result = await Generate(SeasonsGetter([At(Season.Summer(), 2026), At(Season.Fall(), 2026)]),
            coversGetter, updater, postman);

        result.AssertError();
        Assert.False(stored);
        Assert.Equal(nameof(SeasonCardArtworkFailed), Assert.Single(postman.Events).Payload.PayloadTypeName);
    }

    [Fact]
    public async Task Should_Fail_Without_Reading_Covers_When_Seasons_Cannot_Be_Read()
    {
        var coversRead = false;
        SeasonCoversGetter coversGetter = (season, _) =>
        {
            coversRead = true;
            return Task.FromResult(Result<ImmutableArray<string>, StorageError>.Success(Covers(season, 3)));
        };
        AllSeasonsGetter failing = _ => Task.FromResult<Result<ImmutableArray<SeriesSeason>, StorageError>>(Failure());
        var postman = new RecordingPostman();

        var result = await Generate(failing, coversGetter, SucceedingUpdater, postman);

        result.AssertError();
        Assert.False(coversRead);
        Assert.Equal(EventType.Error, Assert.Single(postman.Events).Type);
    }

    [Fact]
    public async Task Should_Send_Error_Admin_Event_When_Artwork_Cannot_Be_Stored()
    {
        SeasonCardArtworkUpdater failing = (_, _) => Task.FromResult<Result<Unit, StorageError>>(Failure());
        var postman = new RecordingPostman();

        var result = await Generate(SeasonsGetter([At(Season.Fall(), 2026)]), CoversGetter(3), failing, postman);

        result.AssertError();
        var stored = Assert.Single(postman.Events);
        Assert.Equal(EventType.Error, stored.Type);
        Assert.Equal(EventTarget.Both, stored.Target);
        Assert.Equal(nameof(SeasonCardArtworkFailed), stored.Payload.PayloadTypeName);
    }

    [Fact]
    public async Task Should_Fail_When_Completed_Event_Cannot_Be_Sent()
    {
        var postman = new RecordingPostman { FailFirstSend = true };

        var result = await Generate(SeasonsGetter([At(Season.Fall(), 2026)]), CoversGetter(3), SucceedingUpdater,
            postman);

        result.AssertError();
        Assert.Equal(EventType.Error, Assert.Single(postman.Events).Type);
    }

    #endregion

    #region Test Helpers

    private static SeriesSeason At(Season season, int year) => new(season, Year.FromNumber(year));

    private static ImmutableArray<string> Covers(SeriesSeason season, int count) =>
        [..Enumerable.Range(1, count).Select(i => $"images/{season.Year}-{season.Season}/cover-{i}.jpg")];

    private static AllSeasonsGetter SeasonsGetter(ImmutableArray<SeriesSeason> seasons) =>
        _ => Task.FromResult(Result<ImmutableArray<SeriesSeason>, StorageError>.Success(seasons));

    private static SeasonCoversGetter CoversGetter(int count) =>
        (season, _) => Task.FromResult(Result<ImmutableArray<string>, StorageError>.Success(Covers(season, count)));

    private static Task<Result<SeasonCardArtwork, SeasonCardArtworkError>> Generate(AllSeasonsGetter seasonsGetter,
        SeasonCoversGetter coversGetter, SeasonCardArtworkUpdater updater, RecordingPostman postman) =>
        SeasonCardArtworkGeneration.Generate(seasonsGetter, coversGetter, updater, postman, new Random(1), Now,
            TestContext.Current.CancellationToken);

    private static SeasonCardArtworkUpdater SucceedingUpdater =>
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
