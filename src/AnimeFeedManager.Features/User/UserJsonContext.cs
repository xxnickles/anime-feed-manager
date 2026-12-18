using AnimeFeedManager.Features.User.Authentication.Events;
using AnimeFeedManager.Features.User.EmailLinks.Events;
using AnimeFeedManager.Features.User.Recovery.Events;

namespace AnimeFeedManager.Features.User;

[JsonSerializable(typeof(UserRegistered))]
[JsonSerializable(typeof(PasskeyRecoveryRequested))]
[JsonSerializable(typeof(RegistrationLinkRequested))]
[JsonSerializable(typeof(RunEmailLinkCleanup))]
[EventPayloadSerializerContext(typeof(UserRegistered))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal partial class UserJsonContext : JsonSerializerContext;
