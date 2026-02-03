using System.Diagnostics;
using System.Xml.Linq;
using AppLock.Agent.Models;

namespace AppLock.Agent.Services;

/// <summary>
/// Manages WDAC (Windows Defender Application Control) policies
/// Generates and applies CI (Code Integrity) policies
/// </summary>
public class PolicyManager
{
    private readonly ILogger<PolicyManager> _logger;
    private readonly ConfigurationService _config;
    private readonly string _policyPath;
    private readonly string _policyBinaryPath;

    public string CurrentPolicyVersion { get; private set; } = "";

    public PolicyManager(ILogger<PolicyManager> logger, ConfigurationService config)
    {
        _logger = logger;
        _config = config;
        
        var appDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "AppLock",
            "Policies"
        );
        
        Directory.CreateDirectory(appDataPath);
        
        _policyPath = Path.Combine(appDataPath, "AppLockPolicy.xml");
        _policyBinaryPath = Path.Combine(appDataPath, "AppLockPolicy.bin");
    }

    public async Task ApplyPolicy(AppControlPolicy policy, CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("Applying policy version {version}", policy.Version);

            // Generate WDAC XML policy
            var policyXml = GenerateWdacPolicy(policy);
            
            // Save XML policy
            await File.WriteAllTextAsync(_policyPath, policyXml, ct);
            _logger.LogDebug("Policy XML saved to {path}", _policyPath);

            if (_config.Mode == PolicyMode.Enforce)
            {
                // Convert to binary and deploy
                await ConvertAndDeployPolicy(ct);
            }
            else
            {
                _logger.LogInformation("Policy saved but not enforced (Mode: {mode})", _config.Mode);
            }

            CurrentPolicyVersion = policy.Version;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to apply policy");
            throw;
        }
    }

    private string GenerateWdacPolicy(AppControlPolicy policy)
    {
        // Create WDAC policy XML
        // This generates a Code Integrity policy that Windows can enforce
        
        var policyId = Guid.NewGuid().ToString();
        
        var xml = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement("SiPolicy",
                new XAttribute("xmlns", "urn:schemas-microsoft-com:sipolicy"),
                new XAttribute(XNamespace.Xmlns + "xsi", "http://www.w3.org/2001/XMLSchema-instance"),
                
                new XElement("VersionEx", "10.0.0.0"),
                new XElement("PolicyTypeID", "{A244370E-44C9-4C06-B551-F6016E563076}"),
                new XElement("PlatformID", "{2E07F7E4-194C-4D20-B7C9-6F44A6C5A234}"),
                new XElement("PolicyID", $"{{{policyId}}}"),
                new XElement("BasePolicyID", $"{{{policyId}}}"),
                
                // Policy rules/options
                new XElement("Rules",
                    CreatePolicyRules(policy)
                ),
                
                // EKUs (Extended Key Usages)
                new XElement("EKUs"),
                
                // File rules for allowed applications
                new XElement("FileRules",
                    CreateFileRules(policy)
                ),
                
                // Signers (certificate-based trust)
                new XElement("Signers",
                    CreateSignerRules(policy)
                ),
                
                // Signing scenarios
                new XElement("SigningScenarios",
                    new XElement("SigningScenario",
                        new XAttribute("Value", "131"),
                        new XAttribute("ID", "ID_SIGNINGSCENARIO_DRIVERS"),
                        new XElement("ProductSigners")
                    ),
                    new XElement("SigningScenario",
                        new XAttribute("Value", "12"),
                        new XAttribute("ID", "ID_SIGNINGSCENARIO_WINDOWS"),
                        new XElement("ProductSigners",
                            CreateProductSigners(policy)
                        )
                    )
                ),
                
                new XElement("UpdatePolicySigners"),
                new XElement("CiSigners"),
                new XElement("HvciOptions", "0"),
                new XElement("Settings")
            )
        );

        return xml.ToString();
    }

    private IEnumerable<XElement> CreatePolicyRules(AppControlPolicy policy)
    {
        var rules = new List<XElement>();
        
        // Basic rules that are usually needed
        if (policy.AllowMicrosoftSigned)
        {
            rules.Add(new XElement("Rule",
                new XElement("Option", "Enabled:Allow Supplemental Policies")
            ));
        }

        if (policy.AuditMode || _config.Mode != PolicyMode.Enforce)
        {
            rules.Add(new XElement("Rule",
                new XElement("Option", "Enabled:Audit Mode")
            ));
        }

        rules.Add(new XElement("Rule",
            new XElement("Option", "Enabled:UMCI")
        ));

        return rules;
    }

    private IEnumerable<XElement> CreateFileRules(AppControlPolicy policy)
    {
        var rules = new List<XElement>();
        var ruleId = 1;

        // Create allow rules for each whitelisted application
        foreach (var app in policy.AllowedApplications)
        {
            if (!string.IsNullOrEmpty(app.Hash))
            {
                // Hash-based rule (most secure)
                rules.Add(new XElement("Allow",
                    new XAttribute("ID", $"ID_ALLOW_A_{ruleId}"),
                    new XAttribute("FriendlyName", app.Name ?? $"App_{ruleId}"),
                    new XAttribute("Hash", app.Hash)
                ));
            }
            else if (!string.IsNullOrEmpty(app.Path))
            {
                // Path-based rule (less secure but more flexible)
                rules.Add(new XElement("Allow",
                    new XAttribute("ID", $"ID_ALLOW_A_{ruleId}"),
                    new XAttribute("FriendlyName", app.Name ?? $"App_{ruleId}"),
                    new XAttribute("FilePath", app.Path)
                ));
            }
            
            ruleId++;
        }

        // Create deny rules for blocked applications
        foreach (var app in policy.BlockedApplications)
        {
            if (!string.IsNullOrEmpty(app.Hash))
            {
                rules.Add(new XElement("Deny",
                    new XAttribute("ID", $"ID_DENY_D_{ruleId}"),
                    new XAttribute("FriendlyName", app.Name ?? $"Blocked_{ruleId}"),
                    new XAttribute("Hash", app.Hash)
                ));
            }
            
            ruleId++;
        }

        return rules;
    }

    private IEnumerable<XElement> CreateSignerRules(AppControlPolicy policy)
    {
        var signers = new List<XElement>();
        var signerId = 1;

        // Add Microsoft as trusted signer if enabled
        if (policy.AllowMicrosoftSigned)
        {
            signers.Add(new XElement("Signer",
                new XAttribute("ID", $"ID_SIGNER_S_{signerId}"),
                new XAttribute("Name", "Microsoft Windows"),
                new XElement("CertRoot",
                    new XAttribute("Type", "Wellknown"),
                    new XAttribute("Value", "03")
                )
            ));
            signerId++;
            
            signers.Add(new XElement("Signer",
                new XAttribute("ID", $"ID_SIGNER_S_{signerId}"),
                new XAttribute("Name", "Microsoft Store"),
                new XElement("CertRoot",
                    new XAttribute("Type", "Wellknown"),
                    new XAttribute("Value", "04")
                )
            ));
            signerId++;
        }

        // Add trusted publishers from policy
        foreach (var publisher in policy.TrustedPublishers)
        {
            signers.Add(new XElement("Signer",
                new XAttribute("ID", $"ID_SIGNER_S_{signerId}"),
                new XAttribute("Name", publisher.Name),
                new XElement("CertRoot",
                    new XAttribute("Type", "TBS"),
                    new XAttribute("Value", publisher.CertificateHash)
                )
            ));
            signerId++;
        }

        return signers;
    }

    private XElement CreateProductSigners(AppControlPolicy policy)
    {
        var signerIds = new List<XElement>();
        var id = 1;

        if (policy.AllowMicrosoftSigned)
        {
            signerIds.Add(new XElement("AllowedSigner", new XAttribute("SignerId", $"ID_SIGNER_S_{id}")));
            id++;
            signerIds.Add(new XElement("AllowedSigner", new XAttribute("SignerId", $"ID_SIGNER_S_{id}")));
            id++;
        }

        foreach (var _ in policy.TrustedPublishers)
        {
            signerIds.Add(new XElement("AllowedSigner", new XAttribute("SignerId", $"ID_SIGNER_S_{id}")));
            id++;
        }

        return new XElement("AllowedSigners", signerIds);
    }

    private async Task ConvertAndDeployPolicy(CancellationToken ct)
    {
        try
        {
            // Convert XML to binary using ConvertFrom-CIPolicy
            var convertProcess = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -Command \"ConvertFrom-CIPolicy -XmlFilePath '{_policyPath}' -BinaryFilePath '{_policyBinaryPath}'\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = Process.Start(convertProcess))
            {
                if (process != null)
                {
                    await process.WaitForExitAsync(ct);
                    
                    if (process.ExitCode != 0)
                    {
                        var error = await process.StandardError.ReadToEndAsync(ct);
                        _logger.LogError("Failed to convert policy: {error}", error);
                        return;
                    }
                }
            }

            _logger.LogInformation("Policy converted to binary successfully");

            // Deploy the policy
            // Copy to the Windows CI policy folder
            var systemPolicyPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "System32",
                "CodeIntegrity",
                "CiPolicies",
                "Active"
            );

            Directory.CreateDirectory(systemPolicyPath);
            
            var destPath = Path.Combine(systemPolicyPath, "AppLockPolicy.bin");
            File.Copy(_policyBinaryPath, destPath, overwrite: true);

            _logger.LogInformation("Policy deployed to {path}", destPath);

            // Refresh the policy (requires admin privileges)
            var refreshProcess = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -Command \"Invoke-CimMethod -Namespace root\\Microsoft\\Windows\\CI -ClassName PS_UpdateAndCompareCIPolicy -MethodName Update -Arguments @{FilePath = $null}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = Process.Start(refreshProcess))
            {
                if (process != null)
                {
                    await process.WaitForExitAsync(ct);
                    _logger.LogInformation("Policy refresh initiated");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to deploy WDAC policy");
            throw;
        }
    }

    public async Task<string> GeneratePolicyFromInventory(List<ApplicationInfo> inventory, CancellationToken ct)
    {
        // Generate a policy that allows all currently installed applications
        // Used for learning mode -> enforce transition
        
        var policy = new AppControlPolicy
        {
            Version = DateTime.UtcNow.ToString("yyyyMMddHHmmss"),
            AllowMicrosoftSigned = true,
            AuditMode = true,
            AllowedApplications = inventory.Select(app => new AllowedApp
            {
                Name = app.Name,
                Path = app.ExecutablePath,
                Hash = app.Hash,
                Publisher = app.Publisher
            }).ToList()
        };

        var xml = GenerateWdacPolicy(policy);
        await File.WriteAllTextAsync(_policyPath + ".generated.xml", xml, ct);
        
        return xml;
    }
}
