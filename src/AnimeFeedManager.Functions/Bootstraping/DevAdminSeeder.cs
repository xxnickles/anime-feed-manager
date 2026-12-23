#if DEBUG
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Shared.Results.Errors;
using AnimeFeedManager.Shared.Types;

namespace AnimeFeedManager.Functions.Bootstraping;

/// <summary>Creates the local admin account without a passkey; its first one is added through /recover. Debug builds only.</summary>
internal static class DevAdminSeeder
{
    // Supplied only by the AppHost.
    private const string EmailKey = "DevAdmin:Email";

    internal static Task SeedDevAdmin(this IServiceProvider services, CancellationToken cancellationToken)
    {
        var configured = services.GetRequiredService<IConfiguration>()[EmailKey];
        if (string.IsNullOrWhiteSpace(configured))
            return Task.CompletedTask;

        if (!Email.IsEmail(configured))
            throw new InvalidOperationException($"{EmailKey} must be a valid email address");

        var clientFactory = services.GetRequiredService<ITableClientFactory>();
        return Seed(
                Email.FromString(configured),
                clientFactory.TableStorageExistentUserGetterByEmail(),
                clientFactory.TableStorageUserEmailIndexReplacer(),
                clientFactory.TableStorageUserUpdater(),
                cancellationToken)
            .Complete(services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DevAdminSeeder)));
    }

    private static Task<Result<Unit, StorageError>> Seed(
        Email email,
        ExistentUserGetterByEmail userGetter,
        UserEmailIndexReplacer indexReplacer,
        UserUpdater updater,
        CancellationToken cancellationToken) =>
        userGetter(email, cancellationToken)
            .Bind(user => user switch
            {
                ValidStoredUser => Task.FromResult(Result<Unit, StorageError>.Success(new Unit())),
                NotAStoredUser => Create(email, Guid.NewGuid().ToString(), indexReplacer, updater, cancellationToken)
            });

    // Index first: one without its user row reads as no account, so an interrupted seed is retried on the next start.
    private static Task<Result<Unit, StorageError>> Create(
        Email email,
        string userId,
        UserEmailIndexReplacer indexReplacer,
        UserUpdater updater,
        CancellationToken cancellationToken) =>
        indexReplacer(email, userId, cancellationToken)
            .Bind(_ => updater(email, userId, UserRole.Admin(), cancellationToken))
            .AddLogOnSuccess(_ => logger => logger.LogInformation("Local admin {user.id} created", userId));
}
#endif
