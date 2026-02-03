namespace AppLock.Agent.Models;

/// <summary>
/// Represents an application execution or block event
/// </summary>
public class AppEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Timestamp { get; set; }
    public AppEventType EventType { get; set; }
    public string? ApplicationName { get; set; }
    public string? ApplicationPath { get; set; }
    public string? Hash { get; set; }
    public string? DeviceName { get; set; }
    public string? UserId { get; set; }
    public string? Details { get; set; }
}

public enum AppEventType
{
    Executed,       // App was run (learning mode)
    Allowed,        // App was allowed by policy
    Blocked,        // App was blocked by policy
    AuditBlock      // App would be blocked (audit mode)
}
