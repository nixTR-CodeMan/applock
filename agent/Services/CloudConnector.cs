using System.Net.Http.Json;
using System.Text.Json;
using AppLock.Agent.Models;

namespace AppLock.Agent.Services;

/// <summary>
/// Handles all communication with the AppLock cloud backend
/// </summary>
public class CloudConnector
{
    private readonly ILogger<CloudConnector> _logger;
    private readonly HttpClient _httpClient;
    private readonly ConfigurationService _config;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public CloudConnector(
        ILogger<CloudConnector> logger, 
        HttpClient httpClient,
        ConfigurationService config)
    {
        _logger = logger;
        _httpClient = httpClient;
        _config = config;

        _httpClient.BaseAddress = new Uri(_config.CloudUrl);
        
        if (!string.IsNullOrEmpty(_config.DeviceToken))
        {
            _httpClient.DefaultRequestHeaders.Authorization = 
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _config.DeviceToken);
        }
    }

    public async Task<bool> RegisterDevice(DeviceInfo deviceInfo, CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "/api/devices/register",
                new
                {
                    hostname = deviceInfo.Hostname,
                    osVersion = deviceInfo.OsVersion,
                    agentVersion = deviceInfo.AgentVersion,
                    lastBootTime = deviceInfo.LastBootTime,
                    organizationId = _config.OrganizationId
                },
                JsonOptions,
                ct
            );

            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<RegistrationResponse>(JsonOptions, ct);
                
                if (result != null && !string.IsNullOrEmpty(result.DeviceToken))
                {
                    _config.SetDeviceToken(result.DeviceToken);
                    _httpClient.DefaultRequestHeaders.Authorization = 
                        new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", result.DeviceToken);
                    
                    _logger.LogInformation("Device registered successfully");
                    return true;
                }
            }

            _logger.LogWarning("Device registration failed: {status}", response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error registering device");
            return false;
        }
    }

    public async Task<AppControlPolicy?> GetPolicy(CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/policies/current", ct);

            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<AppControlPolicy>(JsonOptions, ct);
            }

            if (response.StatusCode == System.Net.HttpStatusCode.NotModified)
            {
                // Policy hasn't changed
                return null;
            }

            _logger.LogWarning("Failed to get policy: {status}", response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching policy from cloud");
            return null;
        }
    }

    public async Task<bool> SendInventory(List<ApplicationInfo> inventory, CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "/api/devices/inventory",
                new
                {
                    deviceName = Environment.MachineName,
                    timestamp = DateTime.UtcNow,
                    applications = inventory.Select(a => new
                    {
                        name = a.Name,
                        path = a.ExecutablePath,
                        hash = a.Hash,
                        publisher = a.Publisher,
                        source = a.Source
                    })
                },
                JsonOptions,
                ct
            );

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Inventory sent successfully ({count} items)", inventory.Count);
                return true;
            }

            _logger.LogWarning("Failed to send inventory: {status}", response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending inventory");
            return false;
        }
    }

    public async Task<bool> SendEvents(List<AppEvent> events, CancellationToken ct)
    {
        if (!events.Any()) return true;

        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "/api/events",
                new
                {
                    deviceName = Environment.MachineName,
                    events = events.Select(e => new
                    {
                        timestamp = e.Timestamp,
                        eventType = e.EventType.ToString(),
                        applicationName = e.ApplicationName,
                        applicationPath = e.ApplicationPath,
                        hash = e.Hash,
                        userId = e.UserId,
                        details = e.Details
                    })
                },
                JsonOptions,
                ct
            );

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Events sent successfully ({count} items)", events.Count);
                return true;
            }

            _logger.LogWarning("Failed to send events: {status}", response.StatusCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending events");
            return false;
        }
    }

    public async Task<bool> SendHeartbeat(CancellationToken ct)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync(
                "/api/devices/heartbeat",
                new
                {
                    deviceName = Environment.MachineName,
                    timestamp = DateTime.UtcNow,
                    status = "online",
                    mode = _config.Mode.ToString(),
                    agentVersion = "1.0.0"
                },
                JsonOptions,
                ct
            );

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Heartbeat failed");
            return false;
        }
    }

    private class RegistrationResponse
    {
        public string? DeviceToken { get; set; }
        public string? DeviceId { get; set; }
    }
}
