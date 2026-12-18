using AnimeFeedManager.Web.Hosting;
using Microsoft.AspNetCore.Identity;

namespace AnimeFeedManager.Web.Features.Security.Identity;

internal static class PasskeyIdentityRegistration
{
    /// <summary>Registers only what <see cref="PasskeyHandler{TUser}"/> needs; no SignInManager, no Identity cookies.</summary>
    internal static IServiceCollection AddPasskeyIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddIdentityCore<PasskeyUser>().AddUserStore<PasskeyUserStore>();
        services.AddScoped<IPasskeyHandler<PasskeyUser>, PasskeyHandler<PasskeyUser>>();
        services.Configure<IdentityPasskeyOptions>(options =>
        {
            // Pinned to the only host CustomHost serves; unset (local), the request host is the relying party.
            options.ServerDomain = configuration[CustomHost.HostNameKey];
            options.ResidentKeyRequirement = "required";
        });
        return services;
    }
}
