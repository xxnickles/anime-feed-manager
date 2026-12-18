using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Infrastructure.Email;
using AnimeFeedManager.Features.User.Authentication.Events;
using AnimeFeedManager.Features.User.Authentication.RegistrationProcess;
using AnimeFeedManager.Features.User.Authentication.Storage.Stores;
using AnimeFeedManager.Features.User.EmailLinks;
using AnimeFeedManager.Shared.Results.Errors;
using AnimeFeedManager.Web.BlazorComponents.Email.Templates;

namespace AnimeFeedManager.Functions.User.Registration;

[Widens<IssueRegistrationLinkError>]
internal partial union RegistrationEmailError(ValidationError, StorageError, Warning, EmailError);

public class OnRegistrationLinkRequested
{
    private static readonly ActivitySource Source = new(Telemetry.UserEmailLinksSource);

    private readonly ITableClientFactory _tableClientFactory;
    private readonly IEmailNotificationSender _emailSender;
    private readonly WebAppHost _webAppHost;
    private readonly ILogger<OnRegistrationLinkRequested> _logger;

    public OnRegistrationLinkRequested(
        ITableClientFactory tableClientFactory,
        IEmailNotificationSender emailSender,
        WebAppHost webAppHost,
        ILogger<OnRegistrationLinkRequested> logger)
    {
        _tableClientFactory = tableClientFactory;
        _emailSender = emailSender;
        _webAppHost = webAppHost;
        _logger = logger;
    }

    // An already registered email ends here with a logged Warning and no email, so requests can't reveal accounts.
    [Function(nameof(OnRegistrationLinkRequested))]
    public async Task Run(
        [QueueTrigger(RegistrationLinkRequested.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        RegistrationLinkRequested request,
        FunctionContext functionContext,
        CancellationToken cancellationToken)
    {
        using var processActivity = request.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(EmailLinkTelemetry.SendRegistrationLinkSpan);
        await RegistrationLink.IssueLink(
                request.Email,
                _tableClientFactory.TableStorageExistentUserGetterByEmail(),
                _tableClientFactory.TableStorageRegistrationLinkSaver(),
                DateTimeOffset.UtcNow,
                cancellationToken)
            .MapError(error => (RegistrationEmailError)error)
            .Bind(issued => SendLink(issued, cancellationToken))
            .MarkActivityErroredOnError()
            .AddLogOnSuccess(issued => logger => logger.LogInformation(
                "Registration link sent for {user.id}", issued.Registration.UserId.ToString()))
            .Complete(_logger);
    }

    private Task<Result<RegistrationLinkIssued, RegistrationEmailError>> SendLink(RegistrationLinkIssued issued,
        CancellationToken cancellationToken) =>
        _emailSender.Send(
                issued.Registration.Email,
                "Create your Anime Feed Manager account",
                RegistrationEmail.AsRenderFragment,
                RegistrationEmailText.Render,
                new RegistrationEmailModel(
                    _webAppHost.Absolute($"register?token={issued.Token.Encode()}"),
                    (int)RegistrationLink.LinkLifetime.TotalMinutes),
                cancellationToken)
            .MapError(error => (RegistrationEmailError)error)
            .Map(_ => issued);
}
