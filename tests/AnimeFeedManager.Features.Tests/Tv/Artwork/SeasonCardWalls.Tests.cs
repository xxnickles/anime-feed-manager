using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Features.Tests.Tv.Artwork;

public class SeasonCardWallsTests
{
    private static readonly Uri BlobRoot = new("http://127.0.0.1:10000/devstoreaccount1");

    #region From

    [Fact]
    public void Should_Fill_Every_Slot_From_The_Season_Covers_When_A_Season_Has_Covers()
    {
        var walls = SeasonCardWalls.From(Artwork(Entry(Season.Fall(), "images/a.jpg", "images/b.jpg", "images/c.jpg")),
            BlobRoot);

        var slots = walls.For(Season.Fall());
        Assert.Equal(SeasonCardWalls.SlotCount, slots.Length);
        Assert.Equal(3, slots.Distinct().Count());
        Assert.Equal(slots[0], slots[3]);
        Assert.All(slots, slot => Assert.StartsWith(BlobRoot.ToString(), slot.ToString()));
    }

    [Fact]
    public void Should_Have_No_Wall_When_A_Season_Has_No_Covers()
    {
        var walls = SeasonCardWalls.From(Artwork(Entry(Season.Fall()), Entry(Season.Summer(), "images/a.jpg")),
            BlobRoot);

        Assert.Empty(walls.For(Season.Fall()));
        Assert.NotEmpty(walls.For(Season.Summer()));
    }

    [Fact]
    public void Should_Have_No_Wall_When_A_Season_Is_Missing_From_The_Artwork()
    {
        var walls = SeasonCardWalls.From(Artwork(Entry(Season.Summer(), "images/a.jpg")), BlobRoot);

        Assert.Empty(walls.For(Season.Winter()));
    }

    #endregion

    #region GetSeasonCardWalls

    [Fact]
    public async Task Should_Return_Empty_Walls_When_No_Artwork_Is_Stored()
    {
        SeasonCardArtworkGetter getter = _ => Task.FromResult<Result<SeasonCardArtwork, StorageError>>(
            new StorageError.NotFound(typeof(SeasonCardArtworkStorage)));

        var result = await getter.GetSeasonCardWalls(BlobRoot, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(walls => Assert.Empty(walls.Walls));
    }

    [Fact]
    public async Task Should_Fail_When_Artwork_Read_Fails_For_Another_Reason()
    {
        SeasonCardArtworkGetter getter = _ => Task.FromResult<Result<SeasonCardArtwork, StorageError>>(
            new StorageError.RequestFailed("table storage request", new InvalidOperationException("boom")));

        var result = await getter.GetSeasonCardWalls(BlobRoot, TestContext.Current.CancellationToken);

        result.AssertError();
    }

    [Fact]
    public async Task Should_Build_Walls_From_Stored_Artwork_When_It_Exists()
    {
        SeasonCardArtworkGetter getter = _ => Task.FromResult(
            Result<SeasonCardArtwork, StorageError>.Success(Artwork(Entry(Season.Spring(), "images/a.jpg"))));

        var result = await getter.GetSeasonCardWalls(BlobRoot, TestContext.Current.CancellationToken);

        result.AssertOnSuccess(walls => Assert.Equal(SeasonCardWalls.SlotCount, walls.For(Season.Spring()).Length));
    }

    #endregion

    #region Test Helpers

    private static SeasonCardCovers Entry(Season season, params string[] covers) =>
        new(new SeriesSeason(season, Year.FromNumber(2026)), [..covers]);

    private static SeasonCardArtwork Artwork(params SeasonCardCovers[] entries) =>
        new(DateTimeOffset.UnixEpoch, [..entries]);

    #endregion
}
