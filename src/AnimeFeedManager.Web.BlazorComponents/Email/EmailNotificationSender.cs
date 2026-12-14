using AnimeFeedManager.Features.Infrastructure.Email;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MailKit;

namespace AnimeFeedManager.Web.BlazorComponents.Email;

/// <summary>
/// Rendered multipart/alternative body
/// </summary>
internal sealed record EmailBody(string Html, string Text);

/// <summary>
/// Sends Blazor-rendered email over SMTP (STARTTLS required).
/// </summary>
public sealed class EmailNotificationSender : IEmailNotificationSender
{
    private readonly SmtpOptions _options;
    private readonly BlazorRenderer _blazorRenderer;

    public EmailNotificationSender(
        IOptions<SmtpOptions> options,
        BlazorRenderer blazorRenderer)
    {
        _options = options.Value;
        _blazorRenderer = blazorRenderer;
    }

    public Task<Result<Unit, EmailError>> Send<TModel>(
        string to,
        string subject,
        EmailTemplateFactory<TModel> templateFactory,
        EmailTextFactory<TModel> textFactory,
        TModel model,
        CancellationToken cancellationToken = default) where TModel : notnull
    {
        try
        {
            return RenderBody(templateFactory, textFactory, model)
                .Bind(body => SendEmailAsync(to, subject, body, cancellationToken));
        }
        catch (Exception ex)
        {
            return Task.FromResult(Result<Unit, EmailError>.Failure(new EmailError.SendFailed(ex)));
        }
    }

    private async Task<Result<EmailBody, EmailError>> RenderBody<TModel>(
        EmailTemplateFactory<TModel> templateFactory,
        EmailTextFactory<TModel> textFactory,
        TModel model) where TModel : notnull
    {
        try
        {
            var htmlContent = await _blazorRenderer.RenderComponent<WrapperComponent>(
                new Dictionary<string, object?>
                {
                    [nameof(WrapperComponent.ChildContent)] = templateFactory(model)
                });

            return new EmailBody(htmlContent, textFactory(model));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new EmailError.RenderFailed(ex);
        }
    }

    private async Task<Result<Unit, EmailError>> SendEmailAsync(
        string to,
        string subject,
        EmailBody body,
        CancellationToken cancellationToken)
    {
        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_options.FromName, _options.FromEmail));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;

            var bodyBuilder = new BodyBuilder
            {
                HtmlBody = body.Html,
                TextBody = body.Text
            };
            message.Body = bodyBuilder.ToMessageBody();

            using var client = new SmtpClient();

            await client.ConnectAsync(_options.Host, _options.Port, SecureSocketOptions.StartTls, cancellationToken);
            await client.AuthenticateAsync(_options.Username, _options.Password, cancellationToken);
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
