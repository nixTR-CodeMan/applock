using AppLock.Agent.Services;

namespace AppLock.Agent;

/// <summary>
/// Main worker service that orchestrates all agent functionality
/// </summary>
public class AgentWorker : BackgroundService
{
    private readonly ILogger<AgentWorker> _logger;
    private readonly ConfigurationService _config;
    private readonly PolicyManager _policyManager;
    private readonly InventoryScanner _inventoryScanner;
    private readonly EventWatcher _eventWatcher;
    private readonly CloudConnector _cloudConnector;

    public AgentWorker(
        ILogger<AgentWorker> logger,
        ConfigurationService config,
        PolicyManager policyManager,
        InventoryScanner inventoryScanner,
        EventWatcher eventWatcher,
        CloudConnector cloudConnector)
    {
        _logger = logger;
        _config = config;
        _policyManager = policyManager;
        _inventoryScanner = inventoryScanner;
        _eventWatcher = eventWatcher;
        _cloudConnector = cloudConnector;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AppLock Agent starting at: {time}", DateTimeOffset.Now);

        try
        {
            // Initial registration with cloud
            await RegisterWithCloud(stoppingToken);

            // Run initial inventory scan
            await RunInventoryScan(stoppingToken);

            // Start event watcher (monitors blocked apps)
            _eventWatcher.Start();

            // Main loop - sync with cloud periodically
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Sync policies from cloud
                    await SyncPolicies(stoppingToken);

                    // Send any pending events
                    await SendPendingEvents(stoppingToken);

                    // Heartbeat
                    await SendHeartbeat(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in main sync loop");
                }

                // Wait before next sync (configurable, default 5 minutes)
                await Task.Delay(TimeSpan.FromMinutes(_config.SyncIntervalMinutes), stoppingToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Fatal error in AgentWorker");
            throw;
        }
    }

    private async Task RegisterWithCloud(CancellationToken ct)
    {
        _logger.LogInformation("Registering with cloud...");
        
        var deviceInfo = new DeviceInfo
        {
            Hostname = Environment.MachineName,
            OsVersion = Environment.OSVersion.ToString(),
            AgentVersion = "1.0.0",
            LastBootTime = GetLastBootTime()
        };

        var registered = await _cloudConnector.RegisterDevice(deviceInfo, ct);
        
        if (registered)
        {
            _logger.LogInformation("Successfully registered with cloud");
        }
        else
        {
            _logger.LogWarning("Failed to register with cloud - will retry");
        }
    }

    private async Task RunInventoryScan(CancellationToken ct)
    {
        _logger.LogInformation("Running inventory scan...");
        
        var inventory = await _inventoryScanner.ScanInstalledApplications(ct);
        
        _logger.LogInformation("Found {count} installed applications", inventory.Count);
        
        // Send inventory to cloud
        await _cloudConnector.SendInventory(inventory, ct);
    }

    private async Task SyncPolicies(CancellationToken ct)
    {
        _logger.LogDebug("Syncing policies from cloud...");
        
        var policy = await _cloudConnector.GetPolicy(ct);
        
        if (policy != null && policy.Version != _policyManager.CurrentPolicyVersion)
        {
            _logger.LogInformation("New policy version {version} received, applying...", policy.Version);
            await _policyManager.ApplyPolicy(policy, ct);
        }
    }

    private async Task SendPendingEvents(CancellationToken ct)
    {
        var events = _eventWatcher.GetPendingEvents();
        
        if (events.Any())
        {
            _logger.LogDebug("Sending {count} events to cloud", events.Count);
            await _cloudConnector.SendEvents(events, ct);
        }
    }

    private async Task SendHeartbeat(CancellationToken ct)
    {
        await _cloudConnector.SendHeartbeat(ct);
    }

    private DateTime GetLastBootTime()
    {
        try
        {
            var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
            return DateTime.Now - uptime;
        }
        catch
        {
            return DateTime.Now;
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("AppLock Agent stopping...");
        _eventWatcher.Stop();
        await base.StopAsync(cancellationToken);
    }
}

public class DeviceInfo
{
    public string Hostname { get; set; } = "";
    public string OsVersion { get; set; } = "";
    public string AgentVersion { get; set; } = "";
    public DateTime LastBootTime { get; set; }
}
