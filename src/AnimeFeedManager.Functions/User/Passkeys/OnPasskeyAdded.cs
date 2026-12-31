using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Infrastructure.Email;
using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Passkeys;
using AnimeFeedManager.Features.User.Passkeys.Events;
using AnimeFeedManager.Shared.Results.Errors;
using AnimeFeedManager.Web.BlazorComponents.Email.Templates;

namespace AnimeFeedManager.Functions.User.Passkeys;

[Widens]
internal partial union PasskeyNoticeError(ValidationError, EmailError);

public class OnPasskeyAdded
{
    private static readonly ActivitySource Source = new(Telemetry.UserAccountsSource);

    private readonly IEmailNotificationSender _emailSender;
    private readonly WebAppHost _webAppHost;
    private readonly ILogger<OnPasskeyAdded> _logger;

    public OnPasskeyAdded(
        IEmailNotificationSender emailSender,
        WebAppHost webAppHost,
        ILogger<OnPasskeyAdded> logger)
    {
        _emailSender = emailSender;
        _webAppHost = webAppHost;
        _logger = logger;
    }

    [Function(nameof(OnPasskeyAdded))]
    public async Task Run(
        [QueueTrigger(PasskeyAdded.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        PasskeyAdded message,
        FunctionContext functionContext,
        CancellationToken cancellationToken)
    {
        using var processActivity = message.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(AccountTelemetry.NotifyPasskeyAddedSpan);
        await UserPasskeys.ParseNotice(message)
            .AsResult()
            .MapError(PasskeyNoticeError.Widen)
            .WithOperationName(nameof(OnPasskeyAdded))
            .WithLogProperty(Telemetry.UserIdTag, message.UserId)
            .Bind(owner => _emailSender.Send(
                owner.Email,
                "A passkey was added to your Anime Feed Manager account",
                PasskeyAddedEmail.AsRenderFragment,
                PasskeyAddedEmailText.Render,
                new PasskeyAddedEmailModel(_webAppHost.Absolute("account")),
                cancellationToken))
            .MarkActivityErroredOnError()
            .Complete(_logger);
    }
}
