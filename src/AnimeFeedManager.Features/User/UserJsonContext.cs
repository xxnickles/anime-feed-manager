using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Features.User.Authentication.Events;
using AnimeFeedManager.Features.User.EmailLinks.Events;
using AnimeFeedManager.Features.User.Recovery.Events;

namespace AnimeFeedManager.Features.User;

[JsonSerializable(typeof(UserRegistered))]
[JsonSerializable(typeof(PasskeyRecoveryRequested))]
[JsonSerializable(typeof(RegistrationLinkRequested))]
[JsonSerializable(typeof(RunEmailLinkCleanup))]
[JsonSerializable(typeof(AccountDeleted))]
[JsonSerializable(typeof(AdminRoleGranted))]
[EventPayloadSerializerContext(typeof(UserRegistered))]
[JsonSerializable(typeof(EmailLinkCleanupCompleted))]
[EventPayloadSerializerContext(typeof(EmailLinkCleanupCompleted))]
[JsonSerializable(typeof(EmailLinkCleanupFailed))]
[EventPayloadSerializerContext(typeof(EmailLinkCleanupFailed))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal partial class UserJsonContext : JsonSerializerContext;
