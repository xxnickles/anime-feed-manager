namespace AnimeFeedManager.Features.Tv.Artwork.Events;

/// <summary>Regenerates the Seasons page card artwork snapshot.</summary>
public sealed record SeasonCardArtworkRequested(bool Run = true) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "season-card-artwork-request";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, TvJsonContext.Default.SeasonCardArtworkRequested);
    }
}

/// <param name="WithCovers">Seasons whose cards show a poster wall.</param>
/// <param name="WithoutCovers">Seasons whose cards keep their default art.</param>
public sealed record SeasonCardArtworkGenerated(
    ImmutableArray<SeriesSeason> WithCovers,
    ImmutableArray<SeriesSeason> WithoutCovers) : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, TvJsonContext.Default.SeasonCardArtworkGenerated);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Season cards artwork updated",
            builder =>
            {
                if (WithCovers.IsEmpty && WithoutCovers.IsEmpty)
                {
                    builder.AddContent(1, "No seasons yet; the cards keep their default art.");
                    return;
                }

                if (!WithCovers.IsEmpty)
                {
                    builder.AddContent(2, "Posters sampled for ");
                    builder.OpenElement(3, "strong");
                    builder.AddContent(4, Names(WithCovers));
                    builder.CloseElement();
                    builder.AddContent(5, ". ");
                }

                if (!WithoutCovers.IsEmpty)
                {
                    builder.OpenElement(6, "strong");
                    builder.AddContent(7, Names(WithoutCovers));
                    builder.CloseElement();
                    builder.AddContent(8, " has no covers yet and keeps the default art.");
                }
            });
    }

    private static string Names(ImmutableArray<SeriesSeason> seasons) =>
        string.Join(", ", seasons.Select(season => $"{season.Year}-{season.Season}"));
}

public sealed record SeasonCardArtworkFailed : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, TvJsonContext.Default.SeasonCardArtworkFailed);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Season cards artwork failed",
            builder => builder.AddContent(1, "Check the logs, then regenerate it from the admin page."));
    }
}
