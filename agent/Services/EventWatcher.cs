using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using AppLock.Agent.Models;

namespace AppLock.Agent.Services;

/// <summary>
/// Monitors Windows Event Log for Code Integrity (WDAC) events
/// and process creation events for learning mode
/// </summary>
public class EventWatcher
{
    private readonly ILogger<EventWatcher> _logger;
    private readonly ConfigurationService _config;
    private readonly ConcurrentQueue<AppEvent> _pendingEvents;
    
    private EventLogWatcher? _codeIntegrityWatcher;
    private EventLogWatcher? _processWatcher;
    private bool _isRunning;

    // Code Integrity Event IDs
    private const int EVENT_CI_BLOCKED = 3077;           // File blocked
    private const int EVENT_CI_AUDIT = 3076;             // File would be blocked (audit mode)
    private const int EVENT_CI_POLICY_LOADED = 3099;     // Policy loaded
    private const int EVENT_CI_SIGNING_INFO = 3089;      // Signing information

    public EventWatcher(ILogger<EventWatcher> logger, ConfigurationService config)
    {
        _logger = logger;
        _config = config;
        _pendingEvents = new ConcurrentQueue<AppEvent>();
    }

    public void Start()
    {
        if (_isRunning) return;

        try
        {
            // Watch Code Integrity events (WDAC blocks)
            StartCodeIntegrityWatcher();

            // Watch process creation events (for learning mode)
            if (_config.Mode == PolicyMode.Learning)
            {
                StartProcessWatcher();
            }

            _isRunning = true;
            _logger.LogInformation("Event watcher started");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start event watcher");
        }
    }

    public void Stop()
    {
        _isRunning = false;

        _codeIntegrityWatcher?.Dispose();
        _codeIntegrityWatcher = null;

        _processWatcher?.Dispose();
        _processWatcher = null;

        _logger.LogInformation("Event watcher stopped");
    }

    private void StartCodeIntegrityWatcher()
    {
        try
        {
            // Query for Code Integrity events
            var query = new EventLogQuery(
                "Microsoft-Windows-CodeIntegrity/Operational",
                PathType.LogName,
                $"*[System[(EventID={EVENT_CI_BLOCKED} or EventID={EVENT_CI_AUDIT})]]"
            );

            _codeIntegrityWatcher = new EventLogWatcher(query);
            _codeIntegrityWatcher.EventRecordWritten += OnCodeIntegrityEvent;
            _codeIntegrityWatcher.Enabled = true;

            _logger.LogDebug("Code Integrity event watcher started");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not start Code Integrity watcher - WDAC may not be enabled");
        }
    }

    private void StartProcessWatcher()
    {
        try
        {
            // Query for process creation events (Security log, event 4688)
            // Requires "Audit Process Creation" to be enabled
            var query = new EventLogQuery(
                "Security",
                PathType.LogName,
                "*[System[EventID=4688]]"
            );

            _processWatcher = new EventLogWatcher(query);
            _processWatcher.EventRecordWritten += OnProcessCreatedEvent;
            _processWatcher.Enabled = true;

            _logger.LogDebug("Process creation watcher started (learning mode)");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not start process watcher - check audit policy");
        }
    }

    private void OnCodeIntegrityEvent(object? sender, EventRecordWrittenEventArgs e)
    {
        if (e.EventRecord == null) return;

        try
        {
            var eventRecord = e.EventRecord;
            var isBlocked = eventRecord.Id == EVENT_CI_BLOCKED;

            // Extract event data
            var filePath = GetEventProperty(eventRecord, "File Name") 
                        ?? GetEventProperty(eventRecord, "FileName")
                        ?? "Unknown";
            
            var processName = GetEventProperty(eventRecord, "Process Name")
                           ?? GetEventProperty(eventRecord, "ProcessName")
                           ?? Path.GetFileName(filePath);

            var hash = GetEventProperty(eventRecord, "SHA256 Hash")
                    ?? GetEventProperty(eventRecord, "SHA256");

            var appEvent = new AppEvent
            {
                Timestamp = eventRecord.TimeCreated ?? DateTime.UtcNow,
                EventType = isBlocked ? AppEventType.Blocked : AppEventType.AuditBlock,
                ApplicationName = processName,
                ApplicationPath = filePath,
                Hash = hash,
                DeviceName = Environment.MachineName,
                UserId = GetEventProperty(eventRecord, "User"),
                Details = eventRecord.FormatDescription()
            };

            _pendingEvents.Enqueue(appEvent);

            _logger.LogInformation(
                "{Action}: {App} ({Path})",
                isBlocked ? "BLOCKED" : "AUDIT",
                processName,
                filePath
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing Code Integrity event");
        }
    }

    private void OnProcessCreatedEvent(object? sender, EventRecordWrittenEventArgs e)
    {
        if (e.EventRecord == null) return;

        try
        {
            var eventRecord = e.EventRecord;

            var processName = GetEventProperty(eventRecord, "NewProcessName")
                           ?? GetEventProperty(eventRecord, "Process Name");
            
            if (string.IsNullOrEmpty(processName)) return;

            // Skip system processes
            if (processName.StartsWith(@"C:\Windows\System32\svchost.exe", StringComparison.OrdinalIgnoreCase))
                return;

            var appEvent = new AppEvent
            {
                Timestamp = eventRecord.TimeCreated ?? DateTime.UtcNow,
                EventType = AppEventType.Executed,
                ApplicationName = Path.GetFileName(processName),
                ApplicationPath = processName,
                Hash = InventoryScanner.ComputeFileHash(processName),
                DeviceName = Environment.MachineName,
                UserId = GetEventProperty(eventRecord, "SubjectUserName")
            };

            _pendingEvents.Enqueue(appEvent);

            _logger.LogDebug("Process executed: {path}", processName);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error processing process creation event");
        }
    }

    private static string? GetEventProperty(EventRecord record, string propertyName)
    {
        try
        {
            // Try to get property from event data
            foreach (var prop in record.Properties)
            {
                if (prop.Value?.ToString() is string value && !string.IsNullOrEmpty(value))
                {
                    // This is a simplified approach - in production you'd use proper XML parsing
                    return value;
                }
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    public List<AppEvent> GetPendingEvents()
    {
        var events = new List<AppEvent>();
        
        while (_pendingEvents.TryDequeue(out var evt))
        {
            events.Add(evt);
        }
        
        return events;
    }

    public int PendingEventCount => _pendingEvents.Count;
}
