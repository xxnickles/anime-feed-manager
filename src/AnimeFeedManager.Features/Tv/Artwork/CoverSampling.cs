namespace AnimeFeedManager.Features.Tv.Artwork;

internal static class CoverSampling
{
    /// <summary>Up to <paramref name="count"/> distinct covers in shuffled order.</summary>
    internal static ImmutableArray<string> Sample(ImmutableArray<string> covers, int count, Random random)
    {
        var distinct = covers.Distinct(StringComparer.Ordinal).ToArray();
        random.Shuffle(distinct);
        return [..distinct.Take(count)];
    }

    /// <summary>Cycles the covers into <paramref name="slotCount"/> slots; empty when there are no covers.</summary>
    internal static ImmutableArray<T> Fill<T>(ImmutableArray<T> covers, int slotCount) =>
        covers.IsEmpty ? [] : [..Enumerable.Range(0, slotCount).Select(slot => covers[slot % covers.Length])];
}
