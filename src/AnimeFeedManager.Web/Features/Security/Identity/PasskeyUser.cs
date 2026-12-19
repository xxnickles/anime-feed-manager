using AnimeFeedManager.Shared.Types;

namespace AnimeFeedManager.Web.Features.Security.Identity;

/// <summary>The user the framework passkey handler sees; the user record itself lives in Features.</summary>
internal sealed record PasskeyUser(NoEmptyString Id, Email Email);
