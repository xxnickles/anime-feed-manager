using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Infrastructure.Email;
using AnimeFeedManager.Features.SystemEvents.Storage.Stores;
using AnimeFeedManager.Features.Tv.Subscriptions.Storage.Stores;
using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Features.User.Accounts.Storage.Stores;
using AnimeFeedManager.Shared.Results.Errors;
using AnimeFeedManager.Web.BlazorComponents.Email.Templates;

namespace AnimeFeedManager.Functions.User.Accounts;

[Widens<AccountPurgeError>]
internal partial union AccountPurgeNoticeError(ValidationError, StorageError, EmailError);

public class OnAccountDeleted
{
    private static readonly ActivitySource Source = new(Telemetry.UserAccountsSource);

    private readonly ITableClientFactory _tableClientFactory;
    private readonly IEmailNotificationSender _emailSender;
    private readonly IDomainPostman _domainPostman;
    private readonly WebAppHost _webAppHost;
    private readonly ILogger<OnAccountDeleted> _logger;

    public OnAccountDeleted(
        ITableClientFactory tableClientFactory,
        IEmailNotificationSender emailSender,
        IDomainPostman domainPostman,
        WebAppHost webAppHost,
        ILogger<OnAccountDeleted> logger)
    {
        _tableClientFactory = tableClientFactory;
        _emailSender = emailSender;
        _domainPostman = domainPostman;
        _webAppHost = webAppHost;
        _logger = logger;
    }

    [Function(nameof(OnAccountDeleted))]
    public async Task Run(
        [QueueTrigger(AccountDeleted.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        AccountDeleted message,
        FunctionContext functionContext,
        CancellationToken cancellationToken)
    {
        using var processActivity = message.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(AccountTelemetry.PurgeSpan);
        var retries = functionContext.HasRetriesLeft();
        var result = await AccountDeletion.Purge(
                message,
                _tableClientFactory.TableStorageUserPartitionPurger(),
                _tableClientFactory.TableStorageUserEmailIndexReleaser(),
                _tableClientFactory.TableStorageUserSubscriptionsPurger,
                _tableClientFactory.TableStorageUserEventsPurger(),
                cancellationToken)
            .MapError(error => (AccountPurgeNoticeError)error)
            .Bind(account => SendNotice(account, cancellationToken))
            .ReportToAdmins(message.UserId, error => retries && IsInfrastructureFailure(error),
                _domainPostman.SendMessages, cancellationToken)
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(account => logger => logger.LogInformation(
                "Account {user.id} purged", account.UserId.ToString()))
            .FlushLogs(_logger);

        if (result.MatchToValue(_ => false, error => retries && IsInfrastructureFailure(error)))
            throw new QueueRetryException("Account purge hit an infrastructure failure; the message will be retried");
    }

    // Every purge step is safe to rerun, so only failures a later attempt can get past are retried.
    private static bool IsInfrastructureFailure(AccountPurgeNoticeError error) =>
        error.Value is StorageError.RequestFailed or EmailError.SendFailed;

    private Task<Result<PurgedAccount, AccountPurgeNoticeError>> SendNotice(PurgedAccount account,
        CancellationToken cancellationToken) =>
        _emailSender.Send(
                account.Email,
                "Your Anime Feed Manager account was deleted",
                AccountDeletedEmail.AsRenderFragment,
                AccountDeletedEmailText.Render,
                new AccountDeletedEmailModel(_webAppHost.Absolute(string.Empty)),
                cancellationToken)
            .MapError(error => (AccountPurgeNoticeError)error)
            .Map(_ => account);
}
