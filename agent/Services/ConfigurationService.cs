namespace AppLock.Agent.Services;

/// <summary>
/// Manages agent configuration and settings
/// </summary>
public class ConfigurationService
{
    private readonly ILogger<ConfigurationService> _logger;
    private readonly string _configPath;

    public ConfigurationService(ILogger<ConfigurationService> logger)
    {
        _logger = logger;
        _configPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "AppLock",
            "config.json"
        );

        LoadConfiguration();
    }

    // Cloud settings
    public string CloudUrl { get; private set; } = "https://api.applock.io";
    public string DeviceToken { get; private set; } = "";
    public string OrganizationId { get; private set; } = "";

    // Sync settings
    public int SyncIntervalMinutes { get; private set; } = 5;
    public int HeartbeatIntervalSeconds { get; private set; } = 60;

    // Policy settings
    public PolicyMode Mode { get; private set; } = PolicyMode.Learning;
    public bool EnableLogging { get; private set; } = true;

    private void LoadConfiguration()
    {
        try
        {
            if (File.Exists(_configPath))
            {
                var json = File.ReadAllText(_configPath);
                var config = System.Text.Json.JsonSerializer.Deserialize<ConfigData>(json);
                
                if (config != null)
                {
                    CloudUrl = config.CloudUrl ?? CloudUrl;
                    DeviceToken = config.DeviceToken ?? DeviceToken;
                    OrganizationId = config.OrganizationId ?? OrganizationId;
                    SyncIntervalMinutes = config.SyncIntervalMinutes > 0 ? config.SyncIntervalMinutes : SyncIntervalMinutes;
                    Mode = config.Mode;
                    EnableLogging = config.EnableLogging;
                }
                
                _logger.LogInformation("Configuration loaded from {path}", _configPath);
            }
            else
            {
                _logger.LogWarning("No configuration file found at {path}, using defaults", _configPath);
                SaveConfiguration(); // Create default config
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load configuration");
        }
    }

    public void SaveConfiguration()
    {
        try
        {
            var dir = Path.GetDirectoryName(_configPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var config = new ConfigData
            {
                CloudUrl = CloudUrl,
                DeviceToken = DeviceToken,
                OrganizationId = OrganizationId,
                SyncIntervalMinutes = SyncIntervalMinutes,
                Mode = Mode,
                EnableLogging = EnableLogging
            };

            var json = System.Text.Json.JsonSerializer.Serialize(config, new System.Text.Json.JsonSerializerOptions 
            { 
                WriteIndented = true 
            });
            
            File.WriteAllText(_configPath, json);
            _logger.LogInformation("Configuration saved to {path}", _configPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save configuration");
        }
    }

    public void SetDeviceToken(string token)
    {
        DeviceToken = token;
        SaveConfiguration();
    }

    public void SetMode(PolicyMode mode)
    {
        Mode = mode;
        SaveConfiguration();
    }

    private class ConfigData
    {
        public string? CloudUrl { get; set; }
        public string? DeviceToken { get; set; }
        public string? OrganizationId { get; set; }
        public int SyncIntervalMinutes { get; set; }
        public PolicyMode Mode { get; set; }
        public bool EnableLogging { get; set; }
    }
}

public enum PolicyMode
{
    Learning,   // Monitor only, don't block
    Audit,      // Log but allow
    Enforce     // Actually block unauthorized apps
}
