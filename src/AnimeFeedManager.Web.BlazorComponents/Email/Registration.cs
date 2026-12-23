using AnimeFeedManager.Features.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AnimeFeedManager.Web.BlazorComponents.Email;

public static class Registration
{
    public static void RegisterEmailSender(this IServiceCollection services, IConfiguration configuration)
    {
#if DEBUG
        if (configuration[DevInbox.HostKey] is { Length: > 0 } inboxHost)
        {
            services.AddSingleton(new DevInbox(inboxHost, configuration.GetValue<int>(DevInbox.PortKey)));
            services.TryAddScoped<IEmailNotificationSender, DevEmailNotificationSender>();
            return;
        }
#endif
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.TryAddScoped<IEmailNotificationSender, EmailNotificationSender>();
    }
}
