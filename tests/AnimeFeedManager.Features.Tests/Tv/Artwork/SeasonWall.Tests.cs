using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tests.Tv.Artwork;

public class SeasonWallTests
{
    private static readonly Uri BlobRoot = new("http://127.0.0.1:10000/devstoreaccount1");

    #region From

    [Fact]
    public void Should_Be_Empty_When_Artwork_Has_No_Covers()
    {
        var wall = SeasonWall.From(Artwork([]), BlobRoot);

        Assert.True(wall.IsEmpty);
    }

    [Fact]
    public void Should_Cycle_Covers_Into_Every_Slot_When_Fewer_Covers_Than_Slots()
    {
        var wall = SeasonWall.From(Artwork(["images/a.jpg", "images/b.jpg", "images/c.jpg"]), BlobRoot);

        Assert.Equal(SeasonWall.SlotCount, wall.Slots.Length);
        Assert.Equal(wall.Slots[0], wall.Slots[3]);
        Assert.Equal(wall.Slots[2], wall.Slots[SeasonWall.SlotCount - 1]);
        Assert.Equal(3, wall.Slots.Distinct().Count());
    }

    [Fact]
    public void Should_Fill_Every_Slot_With_The_Same_Cover_When_Only_One_Exists()
    {
        var wall = SeasonWall.From(Artwork(["images/a.jpg"]), BlobRoot);

        Assert.Equal(SeasonWall.SlotCount, wall.Slots.Length);
        Assert.Single(wall.Slots.Distinct());
    }

    [Theory]
    [InlineData("http://127.0.0.1:10000/devstoreaccount1")]
    [InlineData("http://127.0.0.1:10000/devstoreaccount1/")]
    public void Should_Resolve_Covers_Under_The_Blob_Root_When_Root_Has_Or_Lacks_Trailing_Slash(string root)
    {
        var wall = SeasonWall.From(Artwork(["images/a.jpg"]), new Uri(root));

        Assert.Equal("http://127.0.0.1:10000/devstoreaccount1/images/a.jpg", wall.Slots[0].AbsoluteUri);
    }

    #endregion

    #region GetSeasonWall

    [Fact]
    public async Task Should_Return_Empty_Wall_When_No_Artwork_Is_Stored()
    {
        FeaturedArtworkGetter getter = _ =>
            Task.FromResult<Result<FeaturedArtwork, StorageError>>(new StorageError.NotFound(typeof(FeaturedArtworkStorage)));

        var result = await getter.GetSeasonWall(BlobRoot, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(wall => Assert.True(wall.IsEmpty));
    }

    [Fact]
    public async Task Should_Fail_When_Artwork_Read_Fails_For_Another_Reason()
    {
        FeaturedArtworkGetter getter = _ => Task.FromResult<Result<FeaturedArtwork, StorageError>>(
            new StorageError.RequestFailed("table storage request", new InvalidOperationException("boom")));

        var result = await getter.GetSeasonWall(BlobRoot, TestContext.Current.CancellationToken);

        result.AssertError();
    }

    [Fact]
    public async Task Should_Build_Wall_From_Stored_Artwork_When_It_Exists()
    {
        FeaturedArtworkGetter getter = _ =>
            Task.FromResult(Result<FeaturedArtwork, StorageError>.Success(Artwork(["images/a.jpg"])));

        var result = await getter.GetSeasonWall(BlobRoot, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(wall => Assert.Equal(SeasonWall.SlotCount, wall.Slots.Length));
    }

    #endregion

    #region Test Helpers

    private static FeaturedArtwork Artwork(ImmutableArray<string> covers) =>
        new(TestSeasons.Default, DateTimeOffset.UnixEpoch, covers);

    #endregion
}
