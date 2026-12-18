namespace AnimeFeedManager.Features.Tv.Artwork.Events;

/// <summary>Regenerates the auth-page artwork snapshot from the season's library.</summary>
public sealed record FeaturedArtworkRequested(SeriesSeason Season) : DomainMessage(new Box(TargetQueue))
{
    public const string TargetQueue = "featured-artwork-request";

    public override BinaryData ToBinaryData()
    {
        return BinaryData.FromObjectAsJson(this, TvJsonContext.Default.FeaturedArtworkRequested);
    }
}

public sealed record FeaturedArtworkGenerated(SeriesSeason Season, int CoverCount) : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, TvJsonContext.Default.FeaturedArtworkGenerated);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Login artwork updated",
            builder =>
            {
                builder.OpenElement(1, "strong");
                builder.AddContent(2, $"{Season.Year}-{Season.Season}");
                builder.CloseElement();
                builder.AddContent(3, CoverCount > 0
                    ? $": {CoverCount} covers sampled for the sign-in pages."
                    : " has no covers yet; the sign-in pages show no artwork.");
            });
    }
}

public sealed record FeaturedArtworkFailed(SeriesSeason Season) : SystemNotificationPayload
{
    public override string AsJson()
    {
        return JsonSerializer.Serialize(this, TvJsonContext.Default.FeaturedArtworkFailed);
    }

    public override NotificationComponent AsNotificationComponent()
    {
        return new NotificationComponent("Login artwork failed",
            builder =>
            {
                builder.OpenElement(1, "strong");
                builder.AddContent(2, $"{Season.Year}-{Season.Season}");
                builder.CloseElement();
                builder.AddContent(3, ": check the logs, then regenerate it from the admin page.");
            });
    }
}
