# AppLock Agent

Windows service that enforces application control policies using WDAC (Windows Defender Application Control).

## Features

- **Learning Mode**: Scans installed applications and running processes to build a whitelist
- **Policy Enforcement**: Applies WDAC policies to block unauthorized applications
- **Event Monitoring**: Tracks blocked/allowed application execution events
- **Cloud Sync**: Syncs policies and reports events to the AppLock cloud dashboard

## Architecture

```
┌─────────────────────────────────────────────────────────┐
│                    AppLock Agent                        │
├─────────────────────────────────────────────────────────┤
│  AgentWorker (Main orchestration service)               │
│    ├── ConfigurationService (Settings management)       │
│    ├── PolicyManager (WDAC policy generation/apply)     │
│    ├── InventoryScanner (App discovery)                 │
│    ├── EventWatcher (Block event monitoring)            │
│    └── CloudConnector (API communication)               │
└─────────────────────────────────────────────────────────┘
```

## Requirements

- Windows 10/11 Pro, Enterprise, or Education (WDAC support)
- .NET 8.0 Runtime
- Administrator privileges (for policy enforcement)

## Building

```bash
# Build for Windows x64
dotnet build -c Release

# Publish self-contained executable
dotnet publish -c Release -r win-x64 --self-contained true -o ./publish
```

## Installation

### As Windows Service

```powershell
# Install the service (run as Administrator)
sc.exe create "AppLock Agent" binPath="C:\Program Files\AppLock\AppLockAgent.exe" start=auto

# Start the service
sc.exe start "AppLock Agent"

# Check status
sc.exe query "AppLock Agent"
```

### Configuration

The agent stores configuration in:
```
C:\ProgramData\AppLock\config.json
```

Example configuration:
```json
{
  "CloudUrl": "https://api.applock.io",
  "DeviceToken": "your-device-token",
  "OrganizationId": "your-org-id",
  "SyncIntervalMinutes": 5,
  "Mode": "Learning",
  "EnableLogging": true
}
```

### Policy Modes

| Mode | Behavior |
|------|----------|
| `Learning` | Monitor only - records what apps run without blocking |
| `Audit` | Log what would be blocked, but allow execution |
| `Enforce` | Actually block unauthorized applications |

## How WDAC Integration Works

1. **Policy Generation**: The agent converts cloud policies to WDAC XML format
2. **Policy Conversion**: XML is converted to binary using `ConvertFrom-CIPolicy`
3. **Policy Deployment**: Binary policy is copied to `%WINDIR%\System32\CodeIntegrity\CiPolicies\Active`
4. **Policy Refresh**: Windows is signaled to reload the policy

## Event Sources

The agent monitors these Windows Event Logs:
- `Microsoft-Windows-CodeIntegrity/Operational` - WDAC block events
- `Security` (Event ID 4688) - Process creation (learning mode)

## API Endpoints

The agent communicates with these cloud endpoints:

| Endpoint | Method | Purpose |
|----------|--------|---------|
| `/api/devices/register` | POST | Register new device |
| `/api/devices/heartbeat` | POST | Send heartbeat |
| `/api/devices/inventory` | POST | Upload app inventory |
| `/api/policies/current` | GET | Fetch current policy |
| `/api/events` | POST | Send block events |

## Troubleshooting

### Check logs
```powershell
# View Windows Event Log
Get-WinEvent -LogName Application -FilterXPath "*[System[Provider[@Name='AppLock Agent']]]" | Select-Object -First 20
```

### Check WDAC status
```powershell
# List active CI policies
Get-CimInstance -Namespace root\Microsoft\Windows\CI -ClassName PS_UpdateAndCompareCIPolicy
```

### Test policy
```powershell
# Convert and test policy manually
ConvertFrom-CIPolicy -XmlFilePath "C:\ProgramData\AppLock\Policies\AppLockPolicy.xml" -BinaryFilePath "C:\ProgramData\AppLock\Policies\test.bin"
```

## Development

```bash
# Run in development mode
dotnet run

# Run tests
dotnet test
```

## License

Proprietary - AppLock
