using AppLock.Agent;
using AppLock.Agent.Services;

var builder = Host.CreateApplicationBuilder(args);

// Configure as Windows Service
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "AppLock Agent";
});

// Register services
builder.Services.AddSingleton<ConfigurationService>();
builder.Services.AddSingleton<PolicyManager>();
builder.Services.AddSingleton<InventoryScanner>();
builder.Services.AddSingleton<EventWatcher>();
builder.Services.AddSingleton<CloudConnector>();

// HTTP client for cloud communication
builder.Services.AddHttpClient<CloudConnector>(client =>
{
    client.DefaultRequestHeaders.Add("User-Agent", "AppLock-Agent/1.0");
});

// Main worker service
builder.Services.AddHostedService<AgentWorker>();

var host = builder.Build();
host.Run();
