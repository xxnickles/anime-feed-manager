#if DEBUG
using AnimeFeedManager.Features.Infrastructure.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace AnimeFeedManager.Web.BlazorComponents.Email;

/// <summary>Local inbox address, supplied only by the AppHost.</summary>
internal sealed record DevInbox(string Host, int Port)
{
    internal const string HostKey = "DevInbox:Host";
    internal const string PortKey = "DevInbox:Port";
}

/// <summary>Sends Blazor-rendered email to the local inbox, unencrypted; Debug builds only.</summary>
internal sealed class DevEmailNotificationSender : IEmailNotificationSender
{
    private readonly DevInbox _inbox;
    private readonly BlazorRenderer _blazorRenderer;

    public DevEmailNotificationSender(DevInbox inbox, BlazorRenderer blazorRenderer)
    {
        _inbox = inbox;
        _blazorRenderer = blazorRenderer;
    }

    public Task<Result<Unit, EmailError>> Send<TModel>(
        string to,
        string subject,
        EmailTemplateFactory<TModel> templateFactory,
        EmailTextFactory<TModel> textFactory,
        TModel model,
        CancellationToken cancellationToken = default) where TModel : notnull =>
        RenderBody(templateFactory, textFactory, model)
            .Bind(body => Deliver(to, subject, body, cancellationToken));

    private async Task<Result<EmailBody, EmailError>> RenderBody<TModel>(
        EmailTemplateFactory<TModel> templateFactory,
        EmailTextFactory<TModel> textFactory,
        TModel model) where TModel : notnull
    {
        try
        {
            var html = await _blazorRenderer.RenderComponent<WrapperComponent>(
                new Dictionary<string, object?>
                {
                    [nameof(WrapperComponent.ChildContent)] = templateFactory(model)
                });

            return new EmailBody(html, textFactory(model));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new EmailError.RenderFailed(ex);
        }
    }

    private async Task<Result<Unit, EmailError>> Deliver(
        string to,
        string subject,
        EmailBody body,
        CancellationToken cancellationToken)
    {
        try
        {
            using var message = new MimeMessage();
            message.From.Add(new MailboxAddress("Anime Feed Manager (local)", "noreply@afm.test"));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;
            message.Body = new BodyBuilder { HtmlBody = body.Html, TextBody = body.Text }.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(_inbox.Host, _inbox.Port, SecureSocketOptions.None, cancellationToken);
            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            return new Unit();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new EmailError.SendFailed(ex);
        }
    }
}
#endif
