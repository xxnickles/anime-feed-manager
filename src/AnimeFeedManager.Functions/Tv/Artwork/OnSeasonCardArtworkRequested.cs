using AnimeFeedManager.Features.Seasons.Storage;
using AnimeFeedManager.Features.Tv.Artwork;
using AnimeFeedManager.Features.Tv.Artwork.Events;
using AnimeFeedManager.Features.Tv.Artwork.Storage.Stores;

namespace AnimeFeedManager.Functions.Tv.Artwork;

public class OnSeasonCardArtworkRequested
{
    private static readonly ActivitySource Source = new(Telemetry.TvArtworkSource);

    private readonly ITableClientFactory _tableClientFactory;
    private readonly IDomainPostman _domainPostman;
    private readonly ILogger<OnSeasonCardArtworkRequested> _logger;

    public OnSeasonCardArtworkRequested(
        ITableClientFactory tableClientFactory,
        IDomainPostman domainPostman,
        ILogger<OnSeasonCardArtworkRequested> logger)
    {
        _tableClientFactory = tableClientFactory;
        _domainPostman = domainPostman;
        _logger = logger;
    }

    [Function(nameof(OnSeasonCardArtworkRequested))]
    public async Task Run(
        [QueueTrigger(SeasonCardArtworkRequested.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        SeasonCardArtworkRequested message, FunctionContext functionContext, CancellationToken token)
    {
        using var processActivity = message.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(ArtworkTelemetry.GenerateSeasonCardsSpan);
        await SeasonCardArtworkGeneration.Generate(
                _tableClientFactory.TableStorageAllSeasonsGetter,
                _tableClientFactory.TableStorageSeasonCoversGetter,
                _tableClientFactory.TableStorageSeasonCardArtworkUpdater,
                _domainPostman.SendMessages,
                Random.Shared,
                DateTimeOffset.UtcNow,
                token)
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(artwork => logger => logger.LogInformation(
                "Season card artwork generated: {artwork.season_count} seasons", artwork.Seasons.Length))
            .Complete(_logger);
    }
}
