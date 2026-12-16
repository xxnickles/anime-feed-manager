using AnimeFeedManager.Features.User.Authentication;
using Passwordless;

namespace AnimeFeedManager.Features.User.Passkeys;

[Widens]
public partial union PasskeyRemovalError(ValidationError, AuthError);

public sealed record Passkey(
    CredentialId Id,
    string RpId,
    string Origin,
    string Device,
    string? Nickname,
    string? Country,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastUsedAt);

/// <param name="NotRemoved">Selected passkeys still listed after the deletes ran.</param>
public sealed record PasskeyRemoval(
    ImmutableArray<Passkey> Removed,
    ImmutableArray<Passkey> NotRemoved,
    ImmutableArray<Passkey> Remaining);

internal sealed record RemovalProcess(
    NoEmptyString UserId,
    ImmutableArray<CredentialId> Selected,
    ImmutableArray<Passkey> Owned);

public static class UserPasskeys
{
    private const string SelectionField = "CredentialIds";

    public static async Task<Result<ImmutableArray<Passkey>, AuthError>> List(
        NoEmptyString userId,
        IPasswordlessClient passwordlessClient,
        CancellationToken cancellationToken)
    {
        try
        {
            var credentials = await passwordlessClient.ListCredentialsAsync(userId, cancellationToken);
            return credentials.Select(ToPasskey).ToImmutableArray();
        }
        catch (PasswordlessApiException e)
        {
            return new AuthError.PasswordlessFailure(e);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new AuthError.RequestFailed(e);
        }
    }

    /// <summary>
    /// Removes the selected passkeys of <paramref name="userId"/>. A selection naming an unowned passkey or
    /// <paramref name="currentCredential"/> is rejected whole; a failed delete shows up in <see cref="PasskeyRemoval.NotRemoved"/>.
    /// </summary>
    public static Task<Result<PasskeyRemoval, PasskeyRemovalError>> Remove(
        NoEmptyString userId,
        IEnumerable<string> selectedIds,
        CredentialId currentCredential,
        IPasswordlessClient passwordlessClient,
        CancellationToken cancellationToken) =>
        ParseSelection(selectedIds)
            .MapError(error => (PasskeyRemovalError)error)
            .WithOperationName(nameof(Remove))
            .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
            .Bind(selected => List(userId, passwordlessClient, cancellationToken)
                .Map(owned => new RemovalProcess(userId, selected, owned)))
            .Bind(process => GuardSelection(process, currentCredential))
            .DeleteSelected(passwordlessClient, cancellationToken)
            .ReportRemoval(passwordlessClient, cancellationToken);

    extension(Task<Result<RemovalProcess, PasskeyRemovalError>> process)
    {
        // Never fails: each failed delete is logged, and the follow-up listing decides what was removed.
        private Task<Result<RemovalProcess, PasskeyRemovalError>> DeleteSelected(
            IPasswordlessClient passwordlessClient,
            CancellationToken cancellationToken) =>
            process.Bind(p => Task.WhenAll(p.Selected.Select(id => Delete(id, passwordlessClient, cancellationToken)))
                .Then(results => results.CollectSuccesses(_ => p)));

        private Task<Result<PasskeyRemoval, PasskeyRemovalError>> ReportRemoval(
            IPasswordlessClient passwordlessClient,
            CancellationToken cancellationToken) =>
            process.Bind(p => List(p.UserId, passwordlessClient, cancellationToken)
                .Map(remaining => ToRemoval(p, remaining)));
    }

    private static Result<ImmutableArray<CredentialId>, ValidationError> ParseSelection(IEnumerable<string> selectedIds)
    {
        var raw = selectedIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToArray();
        if (raw.Length == 0)
            return Result<ImmutableArray<CredentialId>, ValidationError>.Failure(
                SelectionError("Select at least one passkey"));

        return raw.Select(id => CredentialId.Parse(id).AsResult())
            .CollectAll(
                ImmutableArray<CredentialId> (parsed) => [.. parsed],
                ValidationError (errors) => new ValidationError.Fields([.. errors.SelectMany(e => e.Errors)]));
    }

    private static Result<RemovalProcess, ValidationError> GuardSelection(RemovalProcess process,
        CredentialId currentCredential) =>
        process.Selected.All(id => !id.Equals(currentCredential) && process.Owned.Any(passkey => passkey.Id.Equals(id)))
            ? Result<RemovalProcess, ValidationError>.Success(process)
            : Result<RemovalProcess, ValidationError>.Failure(
                SelectionError("The selection contains passkeys that can't be removed"));

    private static ValidationError.Fields SelectionError(string message) =>
        new([new FieldError(SelectionField, [message])]);

    private static async Task<Result<CredentialId, AuthError>> Delete(
        CredentialId id,
        IPasswordlessClient passwordlessClient,
        CancellationToken cancellationToken)
    {
        try
        {
            await passwordlessClient.DeleteCredentialAsync(id.Bytes, cancellationToken);
            return id;
        }
        catch (PasswordlessApiException e)
        {
            return new AuthError.PasswordlessFailure(e);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return new AuthError.RequestFailed(e);
        }
    }

    private static PasskeyRemoval ToRemoval(RemovalProcess process, ImmutableArray<Passkey> remaining)
    {
        var selected = process.Selected.ToHashSet();
        var stillListed = remaining.Select(passkey => passkey.Id).ToHashSet();
        var targeted = process.Owned.Where(passkey => selected.Contains(passkey.Id)).ToArray();

        return new PasskeyRemoval(
            [.. targeted.Where(passkey => !stillListed.Contains(passkey.Id))],
            [.. targeted.Where(passkey => stillListed.Contains(passkey.Id))],
            remaining);
    }

    private static Passkey ToPasskey(Credential credential) => new(
        CredentialId.FromBytes(credential.Descriptor.Id),
        credential.RpId ?? string.Empty,
        credential.Origin ?? string.Empty,
        credential.Device ?? string.Empty,
        string.IsNullOrWhiteSpace(credential.Nickname) ? null : credential.Nickname,
        string.IsNullOrWhiteSpace(credential.Country) ? null : credential.Country,
        AsUtc(credential.CreatedAt),
        AsUtc(credential.LastUsedAt));

    // Treated as UTC: the SDK's DateTime values can carry DateTimeKind.Unspecified.
    private static DateTimeOffset AsUtc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
