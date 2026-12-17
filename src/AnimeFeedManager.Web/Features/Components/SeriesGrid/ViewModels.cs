using System.Collections.Immutable;
using System.Text.Json.Serialization;
using AnimeFeedManager.Features.Tv.Library.Storage;
using AnimeFeedManager.Features.Tv.Library.Storage.Stores;
using AnimeFeedManager.Shared.Types;

namespace AnimeFeedManager.Web.Features.Components.SeriesGrid;

public record SeriesCardViewModel(
    string Title,
    ImmutableArray<LabelledTitle> AlternativeTitles,
    string Synopsis,
    Uri? ImageUrl,
    DateTimeOffset? LastUpdated,
    DateTime? NextEpisode);


internal static class SeriesCardViewModelExtensions
{
    internal static SeriesCardViewModel AsSeriesCard(this TvSeries series) =>
        new(series.Title,
            series.AlternativeTitles.ForSearch(series.Title),
            series.Synopsis,
            series.Image,
            series.LastUpdated,
            NextEpisode(series));

    private static DateTime? NextEpisode(TvSeries series) =>
        series is { Broadcast.When: FirstRelease first } && series.Status.ToString() == SeriesStatus.OngoingValue
            ? first.NextExpected(DateTime.UtcNow)
            : null;
}

[JsonSerializable(typeof(string[]))]
internal partial class SeriesGridJsonContext : JsonSerializerContext;
