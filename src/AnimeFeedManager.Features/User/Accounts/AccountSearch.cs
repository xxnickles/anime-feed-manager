using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Passkeys.Storage.Stores;

namespace AnimeFeedManager.Features.User.Accounts;

[Widens]
public partial union AccountSearchError(ValidationError, StorageError);

public sealed record AccountSummary(NoEmptyString UserId, Email Email, UserRole Role, int PasskeyCount);

public closed record AccountLookup;

public sealed record FoundAccount(AccountSummary Account) : AccountLookup;

public sealed record NoAccount : AccountLookup;

public static class AccountSearch
{
    public static Task<Result<AccountLookup, AccountSearchError>> ByEmail(
        string email,
        ExistentUserGetterByEmail userGetter,
        UserPasskeysGetter passkeysGetter,
        CancellationToken cancellationToken) =>
        ParseEmail(email)
            .AsResult()
            .MapError(error => (AccountSearchError)error)
            .WithOperationName(nameof(ByEmail))
            .Bind(validEmail => userGetter(validEmail, cancellationToken))
            .Bind(user => Summarize(user, passkeysGetter, cancellationToken));

    public static Task<Result<AccountLookup, AccountSearchError>> ById(
        NoEmptyString userId,
        ExistentUserGetterById userGetter,
        UserPasskeysGetter passkeysGetter,
        CancellationToken cancellationToken) =>
        userGetter(userId, cancellationToken)
            .MapError(error => (AccountSearchError)error)
            .WithOperationName(nameof(ById))
            .WithLogProperty(Telemetry.UserIdTag, userId.ToString())
            .Bind(user => Summarize(user, passkeysGetter, cancellationToken));

    private static Task<Result<AccountLookup, StorageError>> Summarize(StoredUser user,
        UserPasskeysGetter passkeysGetter, CancellationToken cancellationToken) => user switch
    {
        ValidStoredUser valid => passkeysGetter(valid.UserId, cancellationToken)
            .Map(AccountLookup (passkeys) =>
                new FoundAccount(new AccountSummary(valid.UserId, valid.Email, valid.Role, passkeys.Length))),
        NotAStoredUser => Task.FromResult(Result<AccountLookup, StorageError>.Success(new NoAccount()))
    };

    // ParseAsEmail's message embeds the input, and validation messages get logged.
    private static Validation<Email> ParseEmail(string email) => Email.IsEmail(email)
        ? Validation<Email>.Valid(Email.FromString(email))
        : Validation<Email>.Invalid("The search email is not a valid address");
}
