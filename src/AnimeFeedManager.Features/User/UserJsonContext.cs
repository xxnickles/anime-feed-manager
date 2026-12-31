using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Features.User.Authentication.Events;
using AnimeFeedManager.Features.User.EmailLinks.Events;
using AnimeFeedManager.Features.User.Passkeys.Events;
using AnimeFeedManager.Features.User.Recovery.Events;

namespace AnimeFeedManager.Features.User;

[JsonSerializable(typeof(UserRegistered))]
[JsonSerializable(typeof(PasskeyRecoveryRequested))]
[JsonSerializable(typeof(RegistrationLinkRequested))]
[JsonSerializable(typeof(RunEmailLinkCleanup))]
[JsonSerializable(typeof(AccountDeleted))]
[JsonSerializable(typeof(PasskeyAdded))]
[JsonSerializable(typeof(AdminRoleGranted))]
[JsonSerializable(typeof(AccountPurged))]
[EventPayloadSerializerContext(typeof(AccountPurged))]
[JsonSerializable(typeof(AccountPurgeFailed))]
[EventPayloadSerializerContext(typeof(AccountPurgeFailed))]
[JsonSerializable(typeof(AdminRoleGrantNotified))]
[EventPayloadSerializerContext(typeof(AdminRoleGrantNotified))]
[JsonSerializable(typeof(AdminRoleGrantNoticeFailed))]
[EventPayloadSerializerContext(typeof(AdminRoleGrantNoticeFailed))]
[EventPayloadSerializerContext(typeof(UserRegistered))]
[JsonSerializable(typeof(EmailLinkCleanupCompleted))]
[EventPayloadSerializerContext(typeof(EmailLinkCleanupCompleted))]
[JsonSerializable(typeof(EmailLinkCleanupFailed))]
[EventPayloadSerializerContext(typeof(EmailLinkCleanupFailed))]
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal partial class UserJsonContext : JsonSerializerContext;
