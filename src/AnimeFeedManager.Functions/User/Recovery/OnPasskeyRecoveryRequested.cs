using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Infrastructure.Email;
using AnimeFeedManager.Features.User.EmailLinks;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.Recovery;
using AnimeFeedManager.Features.User.Recovery.Events;
using AnimeFeedManager.Features.User.Recovery.Storage.Stores;
using AnimeFeedManager.Shared.Results.Errors;
using AnimeFeedManager.Web.BlazorComponents.Email.Templates;

namespace AnimeFeedManager.Functions.User.Recovery;

[Widens<IssueRecoveryLinkError>]
internal partial union RecoveryEmailError(ValidationError, StorageError, Warning, EmailError);

public class OnPasskeyRecoveryRequested
{
    private static readonly ActivitySource Source = new(Telemetry.UserEmailLinksSource);

    private readonly ITableClientFactory _tableClientFactory;
    private readonly IEmailNotificationSender _emailSender;
    private readonly WebAppHost _webAppHost;
    private readonly ILogger<OnPasskeyRecoveryRequested> _logger;

    public OnPasskeyRecoveryRequested(
        ITableClientFactory tableClientFactory,
        IEmailNotificationSender emailSender,
        WebAppHost webAppHost,
        ILogger<OnPasskeyRecoveryRequested> logger)
    {
        _tableClientFactory = tableClientFactory;
        _emailSender = emailSender;
        _webAppHost = webAppHost;
        _logger = logger;
    }

    [Function(nameof(OnPasskeyRecoveryRequested))]
    public async Task Run(
        [QueueTrigger(PasskeyRecoveryRequested.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        PasskeyRecoveryRequested request,
        FunctionContext functionContext,
        CancellationToken cancellationToken)
    {
        using var processActivity = request.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(EmailLinkTelemetry.SendRecoveryLinkSpan);
        await PasskeyRecovery.IssueLink(
                request.Email,
                _tableClientFactory.TableStorageExistentUserGetterByEmail(),
                _tableClientFactory.TableStorageRecoveryLinkSaver(),
                DateTimeOffset.UtcNow,
                cancellationToken)
            .MapError(error => (RecoveryEmailError)error)
            .Bind(issued => SendLink(issued, cancellationToken))
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(issued => logger => logger.LogInformation(
                "Recovery link sent to {user.id}", issued.UserId.ToString()))
            .Complete(_logger);
    }

    private Task<Result<RecoveryLinkIssued, RecoveryEmailError>> SendLink(RecoveryLinkIssued issued,
        CancellationToken cancellationToken) =>
        _emailSender.Send(
                issued.Email,
                "Add a new passkey to Anime Feed Manager",
                RecoveryEmail.AsRenderFragment,
                RecoveryEmailText.Render,
                new RecoveryEmailModel(
                    _webAppHost.Absolute($"recover?token={issued.Token.Encode()}"),
                    (int)PasskeyRecovery.LinkLifetime.TotalMinutes),
                cancellationToken)
            .MapError(error => (RecoveryEmailError)error)
            .Map(_ => issued);
}
