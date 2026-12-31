using Aspire.Hosting.Azure;

var builder = DistributedApplication.CreateBuilder(args);

var signalR = builder.AddAzureSignalR("signalr", AzureSignalRServiceMode.Serverless)
    .RunAsEmulator(emulator => emulator.WithImageTag("1.7.2"));

var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator(emulator => emulator.WithImageTag("3.38.0")
            .WithImagePullPolicy(ImagePullPolicy.Missing)
            .WithBindMount(builder.Configuration["AzuriteDataPath"] ?? "../../../azurite-data", "/data")
            .WithLifetime(ContainerLifetime.Persistent)
    );

var blobs = storage.AddBlobs("BlobConnection");
var queues = storage.AddQueues("QueueConnection");
var tables = storage.AddTables("TablesConnection");

builder.AddJavaScriptApp("BuildJsCss", "../AnimeFeedManager.Web", "watch");

var functions = builder.AddAzureFunctionsProject("functions", "../AnimeFeedManager.Functions/AnimeFeedManager.Functions.csproj")
    .WithExternalHttpEndpoints()
    .WithHostStorage(storage)
    .WaitFor(signalR)
    .WithReference(blobs)
    .WaitFor(blobs)
    .WithReference(queues)
    .WaitFor(queues)
    .WithReference(tables)
    .WaitFor(tables)
    .WithEnvironment("SignalRConnectionString", signalR)
    // Every timer needs a schedule: an unresolved setting stops the host.
    .WithEnvironment("FeedNotificationSchedule", "0 0 * * * *")
    // Hourly locally (weekly in Azure), offset from the hourly feed run at :00.
    .WithEnvironment("ScrapingSchedule", "0 10 * * * *")
    .WithEnvironment("SeasonRushScrapingSchedule", "0 0 4 1-20 1,4,7,10 0-5")
    .WithEnvironment("AutomatedBindingSchedule", "0 20 * * * *")
    .WithEnvironment("FeedSettlementSchedule", "0 40 * * * *")
    .WithEnvironment("EmailLinkCleanupSchedule", "0 50 * * * *");

// Smtp:Host in the AppHost user secrets opts out of the local inbox
var smtpHost = builder.Configuration["Smtp:Host"];
var adminEmail = builder.Configuration["DevAdmin:Email"];

if (builder.ExecutionContext.IsRunMode && string.IsNullOrWhiteSpace(smtpHost))
{
    var mailpit = builder.AddContainer("mailpit", "axllent/mailpit", "v1.35.1")
        .WithHttpEndpoint(targetPort: 8025, name: "inbox")
        .WithEndpoint(targetPort: 1025, name: "smtp")
        .WithHttpHealthCheck("/readyz", endpointName: "inbox");
    var smtp = mailpit.GetEndpoint("smtp");

    functions
        .WaitFor(mailpit)
        .WithEnvironment("DevInbox__Host", smtp.Property(EndpointProperty.Host))
        .WithEnvironment("DevInbox__Port", smtp.Property(EndpointProperty.Port));

    adminEmail ??= "admin@afm.test";
}
else
{
    functions
        .WithEnvironment("Smtp__Host", smtpHost)
        .WithEnvironment("Smtp__Port", builder.Configuration["Smtp:Port"] ?? "587")
        .WithEnvironment("Smtp__Username", builder.Configuration["Smtp:Username"])
        .WithEnvironment("Smtp__Password", builder.AddParameter("smtp-password", secret: true))
        .WithEnvironment("Smtp__FromEmail", builder.AddParameter("smtp-from-email"))
        .WithEnvironment("Smtp__FromName", "Anime Feed Manager");
}

if (!string.IsNullOrWhiteSpace(adminEmail))
    functions.WithEnvironment("DevAdmin__Email", adminEmail);

var web = builder.AddDotnetProject("web", "../AnimeFeedManager.Web/AnimeFeedManager.Web.csproj")
    .WaitFor(functions)
    .WithReference(signalR)
    .WaitFor(signalR)
    .WithReference(blobs)
    .WaitFor(blobs)
    .WithReference(queues)
    .WaitFor(queues)
    .WithReference(tables)
    .WaitFor(tables);

// Endpoint reference only; a WaitFor here would cycle with web's WaitFor(functions)
functions.WithEnvironment("WebApp__BaseUrl", web.GetEndpoint("https"));


builder.Build().Run();
