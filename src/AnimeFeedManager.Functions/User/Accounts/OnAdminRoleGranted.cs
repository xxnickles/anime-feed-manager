using AnimeFeedManager.Features.Common;
using AnimeFeedManager.Features.Infrastructure.Email;
using AnimeFeedManager.Features.User.Accounts;
using AnimeFeedManager.Features.User.Accounts.Events;
using AnimeFeedManager.Shared.Results.Errors;
using AnimeFeedManager.Web.BlazorComponents.Email.Templates;

namespace AnimeFeedManager.Functions.User.Accounts;

[Widens]
internal partial union AdminGrantNoticeError(ValidationError, EmailError);

public class OnAdminRoleGranted
{
    private static readonly ActivitySource Source = new(Telemetry.UserAccountsSource);

    private readonly IEmailNotificationSender _emailSender;
    private readonly IDomainPostman _domainPostman;
    private readonly WebAppHost _webAppHost;
    private readonly ILogger<OnAdminRoleGranted> _logger;

    public OnAdminRoleGranted(
        IEmailNotificationSender emailSender,
        IDomainPostman domainPostman,
        WebAppHost webAppHost,
        ILogger<OnAdminRoleGranted> logger)
    {
        _emailSender = emailSender;
        _domainPostman = domainPostman;
        _webAppHost = webAppHost;
        _logger = logger;
    }

    [Function(nameof(OnAdminRoleGranted))]
    public async Task Run(
        [QueueTrigger(AdminRoleGranted.TargetQueue, Connection = StorageRegistrationConstants.QueueConnection)]
        AdminRoleGranted message,
        FunctionContext functionContext,
        CancellationToken cancellationToken)
    {
        using var processActivity = message.StartProcessActivity(functionContext);
        using var activity = Source.StartActivity(AccountTelemetry.NotifyAdminGrantedSpan);
        await AdminRole.ParseGrant(message)
            .AsResult()
            .MapError(error => (AdminGrantNoticeError)error)
            .WithOperationName(nameof(OnAdminRoleGranted))
            .WithLogProperty(Telemetry.UserIdTag, message.UserId)
            .Bind(admin => _emailSender.Send(
                    admin.Email,
                    "You're now an Anime Feed Manager admin",
                    AdminGrantedEmail.AsRenderFragment,
                    AdminGrantedEmailText.Render,
                    new AdminGrantedEmailModel(_webAppHost.Absolute("admin")),
                    cancellationToken)
                .MapError(error => (AdminGrantNoticeError)error)
                .Map(_ => admin))
            .ReportToAdmins(message.UserId, _domainPostman.SendMessages, cancellationToken)
            .MarkActivityErroredOnError()
            .Complete(_logger);
    }
}
