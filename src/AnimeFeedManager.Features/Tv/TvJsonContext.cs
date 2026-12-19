using AnimeFeedManager.Features.Tv.Artwork.Events;
using AnimeFeedManager.Features.Tv.Artwork.Storage;
using AnimeFeedManager.Features.Tv.FeedManager.Events;
using AnimeFeedManager.Features.Tv.FeedManager.Storage;
using AnimeFeedManager.Features.Tv.Library.Events;
using AnimeFeedManager.Features.Tv.Subscriptions.Feed.Events;

namespace AnimeFeedManager.Features.Tv;

// Domain Messages
[JsonSerializable(typeof(UpdatedToOngoing))]
[JsonSerializable(typeof(UpdateTvSeriesEvent))]
[JsonSerializable(typeof(FeedNotification))]
[JsonSerializable(typeof(RunFeedNotification))]
[JsonSerializable(typeof(NyaaFeedCompleted))]
[JsonSerializable(typeof(BindNyaaSeries))]
[JsonSerializable(typeof(BackfillNyaaSeries))]
[JsonSerializable(typeof(RunAutomatedBinding))]
[JsonSerializable(typeof(RunFeedSettlement))]
[JsonSerializable(typeof(FeaturedArtworkRequested))]
[JsonSerializable(typeof(SeasonCardArtworkRequested))]
// Event Payloads
[JsonSerializable(typeof(ScrapTvLibraryResult))]
[EventPayloadSerializerContext(typeof(ScrapTvLibraryResult))]
[JsonSerializable(typeof(ScrapTvLibraryFailedResult))]
[EventPayloadSerializerContext(typeof(ScrapTvLibraryFailedResult))]
[JsonSerializable(typeof(AutoSubscriptionResult))]
[EventPayloadSerializerContext(typeof(AutoSubscriptionResult))]
[JsonSerializable(typeof(NotificationSent))]
[EventPayloadSerializerContext(typeof(NotificationSent))]
[JsonSerializable(typeof(NyaaSeriesBound))]
[EventPayloadSerializerContext(typeof(NyaaSeriesBound))]
[JsonSerializable(typeof(NyaaBindFailed))]
[EventPayloadSerializerContext(typeof(NyaaBindFailed))]
[JsonSerializable(typeof(AutomatedBindingCompleted))]
[EventPayloadSerializerContext(typeof(AutomatedBindingCompleted))]
[JsonSerializable(typeof(AutomatedBindingFailed))]
[EventPayloadSerializerContext(typeof(AutomatedBindingFailed))]
[JsonSerializable(typeof(NyaaBackfillFailed))]
[EventPayloadSerializerContext(typeof(NyaaBackfillFailed))]
[JsonSerializable(typeof(FeaturedArtworkGenerated))]
[EventPayloadSerializerContext(typeof(FeaturedArtworkGenerated))]
[JsonSerializable(typeof(FeaturedArtworkFailed))]
[EventPayloadSerializerContext(typeof(FeaturedArtworkFailed))]
[JsonSerializable(typeof(SeasonCardArtworkGenerated))]
[EventPayloadSerializerContext(typeof(SeasonCardArtworkGenerated))]
[JsonSerializable(typeof(SeasonCardArtworkFailed))]
[EventPayloadSerializerContext(typeof(SeasonCardArtworkFailed))]
// Stored records
[JsonSerializable(typeof(NyaaPoll))]
[JsonSerializable(typeof(FeaturedArtwork))]
[JsonSerializable(typeof(SeasonCardArtwork))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal partial class TvJsonContext : JsonSerializerContext;
