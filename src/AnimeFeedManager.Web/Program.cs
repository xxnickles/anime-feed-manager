using AnimeFeedManager.Features.Infrastructure;
using AnimeFeedManager.Features.Scrapping;
using AnimeFeedManager.ServiceDefaults;
using AnimeFeedManager.Services.Shared;
using AnimeFeedManager.Web.Bootstrapping;
using AnimeFeedManager.Web.Features;
using AnimeFeedManager.Web.Features.Admin.Endpoints;
using AnimeFeedManager.Web.Features.RealTime;
using AnimeFeedManager.Web.Features.Security.Endpoints;
using AnimeFeedManager.Web.Features.Tv.Endpoints;
using AnimeFeedManager.Web.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.AddWebAppDefaults(
    Telemetry.TvLibraryQueriesSource,
    Telemetry.TvFeedManagerQueriesSource,
    Telemetry.WebAdminSource,
    Telemetry.WebSecuritySource,
    Telemetry.WebTvSource,
    Telemetry.WebRealTimeSource,
    Telemetry.MessagingSource);
builder.RegisterStorageServices();

// Add services to the container.
builder.Services.AddRazorComponents();

builder.Services.AddHttpContextAccessor();
builder.RegisterSecurityServices();
builder.Services.RegisterStorageBasedServices();
builder.Services.RegisterNyaaServices();
builder.RegisterRealTimeServices();


var app = builder.Build();

app.UseCustomHostOnly();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
else
{
    // The developer exception page is a full document; in-page htmx requests get the error dialog instead.
    app.UseWhen(context => HtmxRequestMiddleware.GetHtmxRequestType(context) is Partial,
        branch => branch.UseExceptionHandler("/Error", createScopeForErrors: true));
}

// Own scope: the re-execute is a second Blazor render, and the first render's scoped services refuse re-initialization.
app.UseStatusCodePagesWithReExecute("/status-code/{0}", createScopeForStatusCodePages: true);

// Custom middlewares to add HTMX feature to the request and control behavior of HX- related request
app.UseHtmx();

app.UseHttpsRedirection();
app.MapStaticAssets();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();
app.MapRazorComponents<App>();

var endpointsGroup = app
    .MapGroup(string.Empty);

endpointsGroup.MapSecurityEndpoints();
endpointsGroup.MapAdminEndpoints();
endpointsGroup.MapTvSubscriptionsEndpoints();
endpointsGroup.MapRealTimeEndpoints();

app.Run();