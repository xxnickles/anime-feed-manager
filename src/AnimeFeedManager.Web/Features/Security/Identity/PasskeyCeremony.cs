using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Authentication.LoginProcess;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Shared.Types;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AnimeFeedManager.Web.Features.Security.Identity;

/// <summary>A passkey the handler verified at creation, with the user its options were made for.</summary>
internal sealed record AttestedPasskey(NoEmptyString UserId, Email Email, StoredPasskey Passkey);

/// <summary>Runs the framework passkey handler; options set the ceremony cookie, verification consumes it.</summary>
internal static class PasskeyCeremony
{
    internal static Task<Result<string, AuthError>> CreationOptions(HttpContext context, NoEmptyString userId,
        Email email) =>
        Run(async () =>
        {
            var result = await Handler(context).MakeCreationOptionsAsync(
                new PasskeyUserEntity { Id = userId, Name = email, DisplayName = email }, context);
            CeremonyCookie.Write(context, CeremonyPurpose.Attestation, StateOf(result.AttestationState), Lifetime(context));
            return Result<string, AuthError>.Success(result.CreationOptionsJson);
        });

    // Email comes back from the protected state, so the caller can't swap the account the passkey was made for.
    internal static Task<Result<AttestedPasskey, AuthError>> Attest(HttpContext context, string credentialJson) =>
        CeremonyCookie.Take(context, CeremonyPurpose.Attestation)
            .Bind(state => Run(async () =>
            {
                var result = await Handler(context).PerformAttestationAsync(new PasskeyAttestationContext
                {
                    HttpContext = context,
                    CredentialJson = credentialJson,
                    AttestationState = state
                });
                return result.Succeeded
                    ? ToAttested(result.UserEntity, result.Passkey)
                    : new AuthError.PasskeyRejected(result.Failure.Message);
            }));

    /// <summary>Usernameless: the browser offers every passkey it holds for this site.</summary>
    internal static Task<Result<string, AuthError>> RequestOptions(HttpContext context) =>
        Run(async () =>
        {
            var result = await Handler(context).MakeRequestOptionsAsync(null, context);
            CeremonyCookie.Write(context, CeremonyPurpose.Assertion, StateOf(result.AssertionState), Lifetime(context));
            return Result<string, AuthError>.Success(result.RequestOptionsJson);
        });

    internal static Task<Result<VerifiedPasskeyUse, AuthError>> Assert(HttpContext context, string credentialJson) =>
        CeremonyCookie.Take(context, CeremonyPurpose.Assertion)
            .Bind(state => Run<VerifiedPasskeyUse>(async () =>
            {
                var result = await Handler(context).PerformAssertionAsync(new PasskeyAssertionContext
                {
                    HttpContext = context,
                    CredentialJson = credentialJson,
                    AssertionState = state
                });
                return result.Succeeded
                    ? new VerifiedPasskeyUse(result.User.Id, CredentialId.FromBytes(result.Passkey.CredentialId),
                        result.Passkey.SignCount, result.Passkey.IsBackedUp)
                    : new AuthError.PasskeyRejected(result.Failure.Message);
            }));

    private static Result<AttestedPasskey, AuthError> ToAttested(PasskeyUserEntity entity, UserPasskeyInfo passkey) =>
        Email.IsEmail(entity.Name) && !string.IsNullOrWhiteSpace(entity.Id)
            ? new AttestedPasskey(NoEmptyString.FromString(entity.Id), Email.FromString(entity.Name),
                passkey.ToStoredPasskey())
            : new AuthError.PasskeyRejected("The ceremony state names no usable user");

    private static string StateOf(string? state) =>
        state ?? throw new InvalidOperationException("The passkey handler issued options without ceremony state");

    private static async Task<Result<T, AuthError>> Run<T>(Func<Task<Result<T, AuthError>>> ceremony)
    {
        try
        {
            return await ceremony();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new AuthError.RequestFailed(e);
        }
    }

    private static IPasskeyHandler<PasskeyUser> Handler(HttpContext context) =>
        context.RequestServices.GetRequiredService<IPasskeyHandler<PasskeyUser>>();

    private static TimeSpan Lifetime(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptions<IdentityPasskeyOptions>>().Value.AuthenticatorTimeout;
}
