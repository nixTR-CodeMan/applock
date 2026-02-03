namespace AppLock.Agent.Models;

/// <summary>
/// Represents an application discovered during inventory scanning
/// </summary>
public class ApplicationInfo
{
    public string? Name { get; set; }
    public string? ExecutablePath { get; set; }
    public string? Hash { get; set; }
    public string? Publisher { get; set; }
    public string? Version { get; set; }
    public string? Source { get; set; }  // "Registry", "FileSystem", "Process"
    public bool IsRunning { get; set; }
    public DateTime? DiscoveredAt { get; set; } = DateTime.UtcNow;
}
