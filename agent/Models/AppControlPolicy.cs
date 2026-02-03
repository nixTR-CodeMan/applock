namespace AppLock.Agent.Models;

/// <summary>
/// Represents an application control policy received from the cloud
/// </summary>
public class AppControlPolicy
{
    public string Version { get; set; } = "";
    public string? Name { get; set; }
    public string? Description { get; set; }
    
    // Policy behavior
    public bool AuditMode { get; set; } = true;
    public bool AllowMicrosoftSigned { get; set; } = true;
    public bool AllowWindowsStore { get; set; } = true;
    
    // Explicitly allowed applications
    public List<AllowedApp> AllowedApplications { get; set; } = new();
    
    // Explicitly blocked applications
    public List<BlockedApp> BlockedApplications { get; set; } = new();
    
    // Trusted publishers (certificate-based)
    public List<TrustedPublisher> TrustedPublishers { get; set; } = new();
    
    // Trusted paths (folder-based)
    public List<TrustedPath> TrustedPaths { get; set; } = new();
    
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class AllowedApp
{
    public string? Name { get; set; }
    public string? Path { get; set; }
    public string? Hash { get; set; }
    public string? Publisher { get; set; }
    public string? MinVersion { get; set; }
    public string? MaxVersion { get; set; }
    public string? Comment { get; set; }
}

public class BlockedApp
{
    public string? Name { get; set; }
    public string? Path { get; set; }
    public string? Hash { get; set; }
    public string? Publisher { get; set; }
    public string? Reason { get; set; }
}

public class TrustedPublisher
{
    public string Name { get; set; } = "";
    public string CertificateHash { get; set; } = "";
    public string? Comment { get; set; }
}

public class TrustedPath
{
    public string Path { get; set; } = "";
    public bool Recursive { get; set; } = true;
    public string? Comment { get; set; }
}
