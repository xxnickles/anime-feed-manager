using AnimeFeedManager.Features.User.EmailLinks;
using AnimeFeedManager.Features.User.EmailLinks.Storage;
using AnimeFeedManager.Features.User.EmailLinks.Storage.Stores;

namespace AnimeFeedManager.Features.User.Authentication.Storage.Stores;

public closed record StoredRegistrationLink;

/// <summary>A registration link with the email it proves and the user id its account will get.</summary>
public sealed record FoundRegistrationLink(Email Email, NoEmptyString UserId, DateTimeOffset ExpiresAt, ETag ETag)
    : StoredRegistrationLink;

public sealed record NoRegistrationLink : StoredRegistrationLink;

public delegate Task<Result<Unit, StorageError>> RegistrationLinkSaver(EmailLinkTokenHash hash, Email email,
    NoEmptyString userId, DateTimeOffset expiresAt, CancellationToken cancellationToken = default);

public delegate Task<Result<StoredRegistrationLink, StorageError>> RegistrationLinkGetter(EmailLinkTokenHash hash,
    CancellationToken cancellationToken = default);

public static class RegistrationLinkStore
{
    extension(ITableClientFactory clientFactory)
    {
        public RegistrationLinkSaver TableStorageRegistrationLinkSaver() =>
            (hash, email, userId, expiresAt, cancellationToken) => clientFactory.GetClient<EmailLinkStorage>()
                .WithOperationName(nameof(TableStorageRegistrationLinkSaver))
                .WithLogProperty(Telemetry.UserIdTag, userId)
                .Bind(client => client.TryExecute<EmailLinkStorage>(c => c.AddEntityAsync(new EmailLinkStorage
                    {
                        RowKey = hash,
                        Purpose = EmailLinkPurpose.Registration,
                        UserId = userId,
                        Email = email,
                        ExpiresAt = expiresAt
                    }, cancellationToken)))
                .WithDefaultMap();

        public RegistrationLinkGetter TableStorageRegistrationLinkGetter() =>
            (hash, cancellationToken) => clientFactory.GetClient<EmailLinkStorage>()
                .WithOperationName(nameof(TableStorageRegistrationLinkGetter))
                .Bind(client => client.QueryLink(EmailLinkPurpose.Registration, hash, cancellationToken))
                .Bind(ParseAsLink);
    }

    private static Result<StoredRegistrationLink, StorageError> ParseAsLink(ImmutableArray<EmailLinkStorage> rows)
    {
        if (rows.IsEmpty)
            return new NoRegistrationLink();

        var row = rows[0];
        return row.Email.ParseAsEmail()
            .And(row.UserId.ParseAsNonEmpty())
            .Map(StoredRegistrationLink (parsed) =>
                new FoundRegistrationLink(parsed.Item1, parsed.Item2, row.ExpiresAt, row.ETag))
            .AsResult()
            .MapError(StorageError (fields) => new StorageError.InvalidRecord(typeof(EmailLinkStorage), fields.Errors));
    }
}
