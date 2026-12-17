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

// Values from AppHost user secrets: Parameters:smtp-password, Parameters:smtp-from-email
var smtpPassword = builder.AddParameter("smtp-password", secret: true);
var smtpFromEmail = builder.AddParameter("smtp-from-email");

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
    // Here, not local.settings.json (gitignored): an unresolved timer setting stops the host.
    // Hourly locally (daily in Azure), offset from the hourly feed run at :00.
    .WithEnvironment("AutomatedBindingSchedule", "0 20 * * * *")
    .WithEnvironment("FeedSettlementSchedule", "0 40 * * * *")
    .WithEnvironment("RecoveryLinkCleanupSchedule", "0 50 * * * *")
    .WithEnvironment("Smtp__Host", "smtp.resend.com")
    .WithEnvironment("Smtp__Port", "587")
    .WithEnvironment("Smtp__Username", "resend")
    .WithEnvironment("Smtp__Password", smtpPassword)
    .WithEnvironment("Smtp__FromEmail", smtpFromEmail)
    .WithEnvironment("Smtp__FromName", "Anime Feed Manager");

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
