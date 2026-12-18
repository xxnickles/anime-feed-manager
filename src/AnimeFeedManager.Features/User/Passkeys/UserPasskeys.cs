using System.Globalization;
using AnimeFeedManager.Features.User.Authentication;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;

namespace AnimeFeedManager.Features.User.Passkeys;

[Widens]
public partial union PasskeyRemovalError(ValidationError, StorageError);

[Widens]
public partial union PasskeyRenameError(ValidationError, StorageError);

[Widens]
public partial union PasskeyAddError(AuthError, StorageError);

/// <param name="NotRemoved">Selected passkeys still listed after the deletes ran.</param>
public sealed record PasskeyRemoval(
    ImmutableArray<StoredPasskey> Removed,
    ImmutableArray<StoredPasskey> NotRemoved,
    ImmutableArray<StoredPasskey> Remaining);

internal sealed record RemovalProcess(
    NoEmptyString UserId,
    ImmutableArray<CredentialId> Selected,
    ImmutableArray<StoredPasskey> Owned);

public static class UserPasskeys
{
    public const int NameMaxLength = 50;
    private const string SelectionField = "CredentialIds";
    private const string NameField = "Name";

    public static string DefaultName(DateTimeOffset createdAt) =>
        $"Passkey ({createdAt.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)})";

    public static Task<Result<ImmutableArray<StoredPasskey>, StorageError>> List(
        NoEmptyString userId,
        UserPasskeysGetter getter,
        CancellationToken cancellationToken) =>
        getter(userId, cancellationToken);

    /// <summary>Stores a verified passkey for <paramref name="userId"/>; fails with <see cref="AuthError.PasskeyAlreadyRegistered"/> when its id is taken.</summary>
    public static Task<Result<StoredPasskey, PasskeyAddError>> Add(
        NoEmptyString userId,
        StoredPasskey passkey,
        PasskeyAdder adder,
        CancellationToken cancellationToken) =>
        adder(userId, passkey, cancellationToken)
            .MapError(AsAddError)
            .WithOperationName(nameof(Add))
            .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
            .Map(_ => passkey);

    /// <summary>
    /// Removes the selected passkeys of <paramref name="userId"/>. A selection naming an unowned passkey or
    /// <paramref name="currentCredential"/> is rejected whole; a failed delete shows up in <see cref="PasskeyRemoval.NotRemoved"/>.
    /// </summary>
    public static Task<Result<PasskeyRemoval, PasskeyRemovalError>> Remove(
        NoEmptyString userId,
        IEnumerable<string> selectedIds,
        CredentialId currentCredential,
        UserPasskeysGetter getter,
        PasskeyRemover remover,
        CancellationToken cancellationToken) =>
        ParseSelection(selectedIds)
            .MapError(error => (PasskeyRemovalError)error)
            .WithOperationName(nameof(Remove))
            .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
            .Bind(selected => getter(userId, cancellationToken)
                .Map(owned => new RemovalProcess(userId, selected, owned)))
            .Bind(process => GuardSelection(process, currentCredential))
            .DeleteSelected(remover, cancellationToken)
            .ReportRemoval(getter, cancellationToken);

    /// <summary>Fails with <see cref="StorageError.NotFound"/> when <paramref name="userId"/> has no such passkey.</summary>
    public static Task<Result<Unit, PasskeyRenameError>> Rename(
        NoEmptyString userId,
        string credentialId,
        string name,
        PasskeyRenamer renamer,
        CancellationToken cancellationToken) =>
        CredentialId.Parse(credentialId)
            .And(ParseName(name))
            .AsResult()
            .MapError(error => (PasskeyRenameError)(ValidationError)error)
            .WithOperationName(nameof(Rename))
            .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
            .Bind(parsed => renamer(userId, parsed.Item1, parsed.Item2, cancellationToken));

    extension(Task<Result<RemovalProcess, PasskeyRemovalError>> process)
    {
        // Never fails: each failed delete is logged, and the follow-up listing decides what was removed.
        private Task<Result<RemovalProcess, PasskeyRemovalError>> DeleteSelected(
            PasskeyRemover remover,
            CancellationToken cancellationToken) =>
            process.Bind(p => Task.WhenAll(p.Selected.Select(id => remover(p.UserId, id, cancellationToken)))
                .Then(results => results.CollectSuccesses(_ => p)));

        private Task<Result<PasskeyRemoval, PasskeyRemovalError>> ReportRemoval(
            UserPasskeysGetter getter,
            CancellationToken cancellationToken) =>
            process.Bind(p => getter(p.UserId, cancellationToken)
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

    private static Validation<NoEmptyString> ParseName(string name) => name.Trim() switch
    {
        "" => Validation<NoEmptyString>.Invalid(new FieldError(NameField, ["The name can't be empty"])),
        { Length: > NameMaxLength } => Validation<NoEmptyString>.Invalid(
            new FieldError(NameField, [$"The name can't be longer than {NameMaxLength} characters"])),
        var trimmed => Validation<NoEmptyString>.Valid(NoEmptyString.FromString(trimmed))
    };

    private static PasskeyAddError AsAddError(StorageError error) =>
        error is StorageError.AlreadyExists ? (AuthError)new AuthError.PasskeyAlreadyRegistered() : error;

    private static PasskeyRemoval ToRemoval(RemovalProcess process, ImmutableArray<StoredPasskey> remaining)
    {
        var selected = process.Selected.ToHashSet();
        var stillListed = remaining.Select(passkey => passkey.Id).ToHashSet();
        var targeted = process.Owned.Where(passkey => selected.Contains(passkey.Id)).ToArray();

        return new PasskeyRemoval(
            [.. targeted.Where(passkey => !stillListed.Contains(passkey.Id))],
            [.. targeted.Where(passkey => stillListed.Contains(passkey.Id))],
            remaining);
    }
}
