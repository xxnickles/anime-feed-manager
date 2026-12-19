using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Features.Tv.Artwork.Events;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Functions.Tv.Artwork;

public class OnFeaturedArtworkRequested
{
    private static readonly ActivitySource Source = new(Telemetry.TvArtworkSource);

    private readonly ITableClientFactory _tableClientFactory;
    private readonly IDomainPostman _domainPostman;
    private readonly ILogger<OnFeaturedArtworkRequested> _logger;

    public OnFeaturedArtworkRequested(
        ITableClientFactory tableClientFactory,
        IDomainPostman domainPostman,
        ILogger<OnFeaturedArtworkRequested> logger)
    {
        _tableClientFactory = tableClientFactory;
        _domainPostman = domainPostman;
        _logger = logger;
    }

    [Function(nameof(OnFeaturedArtworkRequested))]
    public async Task Run(
        [QueueTrigger(FeaturedArtworkRequested.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        FeaturedArtworkRequested message, FunctionContext functionContext, CancellationToken token)
    {
        using var processActivity = message.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(ArtworkTelemetry.GenerateSpan);
        await FeaturedArtworkGeneration.Generate(
                message.Season,
                _tableClientFactory.TableStorageSeasonCoversGetter,
                _tableClientFactory.TableStorageFeaturedArtworkUpdater,
                _domainPostman.SendMessages,
                Random.Shared,
                DateTimeOffset.UtcNow,
                token)
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(artwork => logger => logger.LogInformation(
                "Login artwork generated: {artwork.cover_count} covers", artwork.Covers.Length))
            .Complete(_logger);
    }
}
