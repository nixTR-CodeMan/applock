using System.Diagnostics;
using System.Management;
using System.Security.Cryptography;
using AppLock.Agent.Models;
using Microsoft.Win32;

namespace AppLock.Agent.Services;

/// <summary>
/// Scans the system for installed applications and running processes
/// Used for learning mode and inventory reporting
/// </summary>
public class InventoryScanner
{
    private readonly ILogger<InventoryScanner> _logger;

    public InventoryScanner(ILogger<InventoryScanner> logger)
    {
        _logger = logger;
    }

    public async Task<List<ApplicationInfo>> ScanInstalledApplications(CancellationToken ct)
    {
        var applications = new List<ApplicationInfo>();

        await Task.Run(() =>
        {
            // Scan registry for installed programs
            ScanRegistry(applications, Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            ScanRegistry(applications, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
            ScanRegistry(applications, Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");

            // Scan common executable locations
            ScanDirectory(applications, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            ScanDirectory(applications, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            
            // Scan Windows directory (system executables)
            ScanDirectory(applications, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32"), shallow: true);

        }, ct);

        // Remove duplicates based on path
        applications = applications
            .Where(a => !string.IsNullOrEmpty(a.ExecutablePath))
            .GroupBy(a => a.ExecutablePath?.ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        _logger.LogInformation("Inventory scan complete: {count} applications found", applications.Count);
        
        return applications;
    }

    public List<ApplicationInfo> GetRunningProcesses()
    {
        var processes = new List<ApplicationInfo>();

        try
        {
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    var mainModule = process.MainModule;
                    if (mainModule != null && !string.IsNullOrEmpty(mainModule.FileName))
                    {
                        var info = new ApplicationInfo
                        {
                            Name = process.ProcessName,
                            ExecutablePath = mainModule.FileName,
                            Hash = ComputeFileHash(mainModule.FileName),
                            Publisher = GetFilePublisher(mainModule.FileName),
                            IsRunning = true
                        };
                        
                        processes.Add(info);
                    }
                }
                catch
                {
                    // Access denied for some system processes - skip
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scanning running processes");
        }

        return processes
            .GroupBy(p => p.ExecutablePath?.ToLowerInvariant())
            .Select(g => g.First())
            .ToList();
    }

    private void ScanRegistry(List<ApplicationInfo> applications, RegistryKey baseKey, string subKeyPath)
    {
        try
        {
            using var key = baseKey.OpenSubKey(subKeyPath);
            if (key == null) return;

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                try
                {
                    using var subKey = key.OpenSubKey(subKeyName);
                    if (subKey == null) continue;

                    var displayName = subKey.GetValue("DisplayName") as string;
                    var installLocation = subKey.GetValue("InstallLocation") as string;
                    var displayIcon = subKey.GetValue("DisplayIcon") as string;
                    var publisher = subKey.GetValue("Publisher") as string;

                    if (string.IsNullOrEmpty(displayName)) continue;

                    // Try to find the main executable
                    string? exePath = null;
                    
                    if (!string.IsNullOrEmpty(displayIcon))
                    {
                        // DisplayIcon often contains the exe path
                        exePath = displayIcon.Split(',')[0].Trim('"');
                    }
                    else if (!string.IsNullOrEmpty(installLocation))
                    {
                        // Look for exe files in install location
                        exePath = FindMainExecutable(installLocation);
                    }

                    if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                    {
                        applications.Add(new ApplicationInfo
                        {
                            Name = displayName,
                            ExecutablePath = exePath,
                            Publisher = publisher,
                            Hash = ComputeFileHash(exePath),
                            Source = "Registry"
                        });
                    }
                }
                catch
                {
                    // Skip problematic entries
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error scanning registry key {path}", subKeyPath);
        }
    }

    private void ScanDirectory(List<ApplicationInfo> applications, string path, bool shallow = false)
    {
        if (!Directory.Exists(path)) return;

        try
        {
            var searchOption = shallow ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories;
            var exeFiles = Directory.GetFiles(path, "*.exe", searchOption);

            foreach (var exePath in exeFiles)
            {
                try
                {
                    var fileInfo = new FileInfo(exePath);
                    
                    // Skip very small files (likely not real executables)
                    if (fileInfo.Length < 10000) continue;

                    // Skip installer/uninstaller executables
                    var fileName = Path.GetFileNameWithoutExtension(exePath).ToLowerInvariant();
                    if (fileName.Contains("unins") || fileName.Contains("setup") || fileName.Contains("install"))
                        continue;

                    applications.Add(new ApplicationInfo
                    {
                        Name = Path.GetFileNameWithoutExtension(exePath),
                        ExecutablePath = exePath,
                        Publisher = GetFilePublisher(exePath),
                        Hash = ComputeFileHash(exePath),
                        Source = "FileSystem"
                    });
                }
                catch
                {
                    // Skip files we can't access
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error scanning directory {path}", path);
        }
    }

    private string? FindMainExecutable(string directory)
    {
        if (!Directory.Exists(directory)) return null;

        try
        {
            var exeFiles = Directory.GetFiles(directory, "*.exe", SearchOption.TopDirectoryOnly);
            
            // Prefer exe files that match the directory name
            var dirName = Path.GetFileName(directory)?.ToLowerInvariant();
            var match = exeFiles.FirstOrDefault(f => 
                Path.GetFileNameWithoutExtension(f).ToLowerInvariant().Contains(dirName ?? ""));
            
            return match ?? exeFiles.FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    public static string? ComputeFileHash(string filePath)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            using var sha256 = SHA256.Create();
            var hash = sha256.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }

    public static string? GetFilePublisher(string filePath)
    {
        try
        {
            var versionInfo = FileVersionInfo.GetVersionInfo(filePath);
            return versionInfo.CompanyName;
        }
        catch
        {
            return null;
        }
    }
}
