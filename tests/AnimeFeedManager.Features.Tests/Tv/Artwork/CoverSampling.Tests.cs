using AnimeFeedManager.Features.Tv.Artwork;

namespace AnimeFeedManager.Features.Tests.Tv.Artwork;

public class CoverSamplingTests
{
    #region Sample

    [Fact]
    public void Should_Return_Every_Distinct_Cover_When_Fewer_Than_Count()
    {
        var sample = CoverSampling.Sample(["a.jpg", "b.jpg", "a.jpg", "c.jpg"], 8, new Random(1));

        Assert.Equal(["a.jpg", "b.jpg", "c.jpg"], sample.Order());
    }

    [Fact]
    public void Should_Cap_At_Count_Distinct_Covers_When_Library_Has_More()
    {
        var covers = Covers(18);

        var sample = CoverSampling.Sample(covers, 8, new Random(1));

        Assert.Equal(8, sample.Length);
        Assert.Equal(sample.Length, sample.Distinct().Count());
        Assert.All(sample, cover => Assert.Contains(cover, covers));
    }

    [Fact]
    public void Should_Return_Empty_When_Library_Has_No_Covers()
    {
        var sample = CoverSampling.Sample([], 8, new Random(1));

        Assert.Empty(sample);
    }

    #endregion

    #region Fill

    [Fact]
    public void Should_Cycle_Covers_In_Order_When_Fewer_Covers_Than_Slots()
    {
        var slots = CoverSampling.Fill<string>(["a", "b", "c"], 7);

        Assert.Equal(["a", "b", "c", "a", "b", "c", "a"], slots);
    }

    [Fact]
    public void Should_Keep_The_First_Covers_When_More_Covers_Than_Slots()
    {
        var slots = CoverSampling.Fill<string>(["a", "b", "c"], 2);

        Assert.Equal(["a", "b"], slots);
    }

    [Fact]
    public void Should_Return_Empty_When_There_Are_No_Covers()
    {
        var slots = CoverSampling.Fill<string>([], 12);

        Assert.Empty(slots);
    }

    #endregion

    #region Test Helpers

    private static ImmutableArray<string> Covers(int count) =>
        [..Enumerable.Range(1, count).Select(i => $"images/cover-{i}.jpg")];

    #endregion
}
