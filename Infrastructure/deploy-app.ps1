[CmdletBinding()]
param(
    [string]$ServerHost = "178.128.186.4",
    [string]$ServerUser = "root",
    [int]$SshPort = 22,
    [string]$SshKeyPath = "C:\Users\Avery\.ssh\id_ed25519",
    [string]$RemoteAppPath = "/var/www/html/list-app",
    [string]$RemoteDataPath = "/var/www/html/list-app/data",
    [string]$RemoteDbFileName = "hiddenlistr.db",
    [string]$RemoteStopCommand = "systemctl stop hiddenlistr",
    [string]$RemoteStartCommand = "systemctl start hiddenlistr",
    [string]$Configuration = "Release",
    [string]$RemoteSqliteCliPath = "sqlite3",
    [string]$TarCliPath = "tar",
    [string]$ArtifactsPath = "",
    [string]$WebProjectPath = "",
    [string]$DomainProjectPath = "",
    [string]$SeedScriptsPath = "",
    [switch]$SkipSshAgent
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Assert-LastExitCode {
    param([string]$Operation)
    if ($LASTEXITCODE -ne 0) {
        throw "$Operation failed with exit code $LASTEXITCODE."
    }
}

function Assert-Command {
    param([string]$CommandName)
    if (-not (Get-Command $CommandName -ErrorAction SilentlyContinue)) {
        throw "Required command '$CommandName' was not found."
    }
}

function Quote-Sh {
    param([string]$Value)
    $singleQuote = [string][char]39
    $escapedSingleQuote = $singleQuote + [string][char]34 + $singleQuote + [string][char]34 + $singleQuote
    return $singleQuote + $Value.Replace($singleQuote, $escapedSingleQuote) + $singleQuote
}

function Invoke-NativeCommand {
    param(
        [string]$FilePath,
        [string[]]$Arguments
    )
    & $FilePath @Arguments
    Assert-LastExitCode "$FilePath $($Arguments -join ' ')"
}

function Invoke-SshCommand {
    param(
        [string]$Command,
        [switch]$Capture,
        [string]$StandardInput = $null
    )
    $sshArguments = @("-p", "$SshPort")
    if (-not [string]::IsNullOrWhiteSpace($SshKeyPath)) {
        $sshArguments += @("-i", $SshKeyPath)
    }
    $sshArguments += @("${ServerUser}@${ServerHost}", $Command)
    if ($null -ne $StandardInput) {
        $output = $StandardInput | & ssh @sshArguments
        Assert-LastExitCode "SSH command failed: $Command"
        if ($Capture) {
            return $output
        }
        return
    }
    if ($Capture) {
        $output = & ssh @sshArguments
        Assert-LastExitCode "SSH command failed: $Command"
        return $output
    }
    & ssh @sshArguments
    Assert-LastExitCode "SSH command failed: $Command"
}

function Invoke-ScpUpload {
    param(
        [string[]]$Sources,
        [string]$Destination
    )
    $scpArguments = @("-P", "$SshPort")
    if (-not [string]::IsNullOrWhiteSpace($SshKeyPath)) {
        $scpArguments += @("-i", $SshKeyPath)
    }
    $scpArguments += $Sources
    $scpArguments += $Destination
    & scp @scpArguments
    Assert-LastExitCode "SCP upload failed: $($Sources -join ', ') -> $Destination"
}

function Invoke-ScpDownload {
    param(
        [string]$Source,
        [string]$Destination
    )
    $scpArguments = @("-P", "$SshPort")
    if (-not [string]::IsNullOrWhiteSpace($SshKeyPath)) {
        $scpArguments += @("-i", $SshKeyPath)
    }
    $scpArguments += "${ServerUser}@${ServerHost}:$Source"
    $scpArguments += $Destination
    & scp @scpArguments
    Assert-LastExitCode "SCP download failed: $Source -> $Destination"
}

function Resolve-RepoPath {
    param([string]$Path)
    if ([string]::IsNullOrWhiteSpace($Path)) {
        throw "Path cannot be empty."
    }
    if ([System.IO.Path]::IsPathRooted($Path)) {
        return [System.IO.Path]::GetFullPath($Path)
    }
    return [System.IO.Path]::GetFullPath((Join-Path $repoRoot $Path))
}

function Get-SshKeyFingerprint {
    param([string]$KeyPath)
    $sshKeygen = Get-Command "ssh-keygen" -ErrorAction SilentlyContinue
    if ($null -eq $sshKeygen) {
        return $null
    }
    $fingerprintOutput = & $sshKeygen.Source -lf $KeyPath -E sha256 2>$null
    if ($LASTEXITCODE -ne 0 -or $null -eq $fingerprintOutput) {
        return $null
    }
    $match = [regex]::Match((@($fingerprintOutput) -join "`n"), "SHA256:[A-Za-z0-9+/=]+")
    if ($match.Success) {
        return $match.Value
    }
    return $null
}

function Initialize-SshAgent {
    param([string]$KeyPath)

    if ([string]::IsNullOrWhiteSpace($KeyPath)) {
        return
    }

    if ($null -eq (Get-Command "ssh-add" -ErrorAction SilentlyContinue)) {
        Write-Warning "ssh-add was not found; SSH may prompt for the key passphrase."
        return
    }

    if ($env:OS -eq "Windows_NT") {
        $agentService = Get-Service -Name "ssh-agent" -ErrorAction SilentlyContinue
        if ($null -eq $agentService) {
            Write-Warning "The ssh-agent service was not found; SSH may prompt for the key passphrase."
            return
        }

        if ($agentService.Status -ne "Running") {
            Write-Host "Starting ssh-agent service..."
            try {
                Start-Service -Name "ssh-agent" -ErrorAction Stop
            }
            catch {
                Write-Warning "Could not start the ssh-agent service. Run this script as administrator or start the service manually. SSH may prompt for the key passphrase."
                return
            }
        }
    }

    & ssh-add -l *> $null
    $sshAddListExitCode = $LASTEXITCODE
    if ($sshAddListExitCode -eq 2) {
        Write-Warning "ssh-agent is not reachable; SSH may prompt for the key passphrase."
        return
    }

    $keyFingerprint = Get-SshKeyFingerprint -KeyPath $KeyPath
    if ($null -ne $keyFingerprint) {
        $loadedKeys = & ssh-add -l -E sha256 2>$null
        if ((@($loadedKeys) -join "`n").Contains($keyFingerprint)) {
            Write-Host "SSH key is already loaded in ssh-agent."
            return
        }
    }
    elseif ($sshAddListExitCode -eq 0) {
        Write-Host "ssh-agent already has keys loaded; skipping ssh-add."
        return
    }

    Write-Host "Loading SSH key into ssh-agent..."
    & ssh-add $KeyPath
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "ssh-add did not complete successfully; SSH may prompt for the key passphrase."
    }
}

if ($ServerHost -like "REPLACE_*" -or $ServerUser -like "REPLACE_*") {
    throw "Set ServerHost and ServerUser at the top of this script before running."
}

if (-not [string]::IsNullOrWhiteSpace($RemoteStopCommand) -and [string]::IsNullOrWhiteSpace($RemoteStartCommand)) {
    throw "RemoteStartCommand must be set when RemoteStopCommand is set."
}

foreach ($commandName in @("dotnet", $TarCliPath, "ssh", "scp")) {
    Assert-Command $commandName
}

if (-not $SkipSshAgent) {
    Initialize-SshAgent -KeyPath $SshKeyPath
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$repoRootFullPath = [System.IO.Path]::GetFullPath($repoRoot)

if ([string]::IsNullOrWhiteSpace($ArtifactsPath)) {
    $ArtifactsPath = "artifacts/deploy"
}
if ([string]::IsNullOrWhiteSpace($WebProjectPath)) {
    $WebProjectPath = "HiddenListR/HiddenListR.csproj"
}
if ([string]::IsNullOrWhiteSpace($DomainProjectPath)) {
    $DomainProjectPath = "HiddenListR.Domain/HiddenListR.Domain.csproj"
}
if ([string]::IsNullOrWhiteSpace($SeedScriptsPath)) {
    $SeedScriptsPath = "HiddenListR.Domain/Scripts"
}

$ArtifactsPath = Resolve-RepoPath $ArtifactsPath
$WebProjectPath = Resolve-RepoPath $WebProjectPath
$DomainProjectPath = Resolve-RepoPath $DomainProjectPath
$SeedScriptsPath = Resolve-RepoPath $SeedScriptsPath

if ($ArtifactsPath -eq $repoRootFullPath -or $ArtifactsPath -eq [System.IO.Path]::GetPathRoot($ArtifactsPath)) {
    throw "ArtifactsPath must not be the repository root or a drive root."
}

foreach ($requiredPath in @($WebProjectPath, $DomainProjectPath, $SeedScriptsPath)) {
    if (-not (Test-Path $requiredPath)) {
        throw "Required path not found: $requiredPath"
    }
}

$publishPath = Join-Path $ArtifactsPath "publish"
$databaseDirectory = Join-Path $ArtifactsPath "data"
$stagingDbPath = Join-Path $databaseDirectory $RemoteDbFileName
$serverDbSnapshotPath = Join-Path $databaseDirectory ("{0}.server-backup{1}" -f [System.IO.Path]::GetFileNameWithoutExtension($RemoteDbFileName), [System.IO.Path]::GetExtension($RemoteDbFileName))
$archivePath = Join-Path $ArtifactsPath "app.tar.gz"
$remoteDbPath = "$($RemoteDataPath.TrimEnd('/'))/$RemoteDbFileName"
$remoteArchivePath = "$($RemoteAppPath.TrimEnd('/'))/app.tar.gz"

Write-Host "Preparing local artifacts..."
if (Test-Path $ArtifactsPath) {
    Remove-Item -Path $ArtifactsPath -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $publishPath, $databaseDirectory | Out-Null

if ([string]::IsNullOrWhiteSpace($RemoteStopCommand)) {
    Write-Host "RemoteStopCommand is empty; the SQLite database may be copied while the app is running."
}

Write-Host "Checking remote paths..."
Invoke-SshCommand -Command "mkdir -p $(Quote-Sh $RemoteAppPath) $(Quote-Sh $RemoteDataPath)"
Invoke-SshCommand -Command "command -v $(Quote-Sh $RemoteSqliteCliPath) >/dev/null"

$databaseState = Invoke-SshCommand -Command "if [ -f $(Quote-Sh $remoteDbPath) ]; then echo present; else echo absent; fi" -Capture
$databaseExists = ($databaseState -contains "present")
$deploymentSucceeded = $false

try {
    if (-not [string]::IsNullOrWhiteSpace($RemoteStopCommand)) {
        Write-Host "Stopping remote application..."
        Invoke-SshCommand -Command $RemoteStopCommand
    }

    if ($databaseExists) {
        $backupPath = "$remoteDbPath.bak.$(Get-Date -Format 'yyyyMMddHHmmss')"
        Write-Host "Backing up remote database..."
        Invoke-SshCommand -Command "cp $(Quote-Sh $remoteDbPath) $(Quote-Sh $backupPath)"
        Write-Host "Downloading remote database snapshot..."
        Invoke-ScpDownload -Source $remoteDbPath -Destination $serverDbSnapshotPath
        Copy-Item -Path $serverDbSnapshotPath -Destination $stagingDbPath -Force
    }

    $localConnectionString = "Data Source=$stagingDbPath"
    $env:ConnectionStrings__DefaultConnection = $localConnectionString

    Write-Host "Restoring dependencies..."
    Invoke-NativeCommand -FilePath "dotnet" -Arguments @("restore", $WebProjectPath)

    Write-Host "Applying EF migrations..."
    Invoke-NativeCommand -FilePath "dotnet" -Arguments @("ef", "--version")
    Invoke-NativeCommand -FilePath "dotnet" -Arguments @(
        "ef", "database", "update",
        "--project", $DomainProjectPath,
        "--startup-project", $WebProjectPath,
        "--configuration", $Configuration,
        "--connection", $localConnectionString
    )

    Write-Host "Uploading migrated database..."
    Invoke-ScpUpload -Sources @($stagingDbPath) -Destination "${ServerUser}@${ServerHost}:$remoteDbPath"

    $seedScripts = Get-ChildItem -Path $SeedScriptsPath -Filter "*.sql" -File | Sort-Object Name
    foreach ($seedScript in $seedScripts) {
        Write-Host "Applying seed script on server: $($seedScript.Name)"
        $scriptSql = Get-Content -Path $seedScript.FullName -Raw
        Invoke-SshCommand -Command "$(Quote-Sh $RemoteSqliteCliPath) $(Quote-Sh $remoteDbPath)" -StandardInput $scriptSql
    }

    Write-Host "Publishing application..."
    Invoke-NativeCommand -FilePath "dotnet" -Arguments @("publish", $WebProjectPath, "-c", $Configuration, "-o", $publishPath)

    Write-Host "Packaging application..."
    Invoke-NativeCommand -FilePath $TarCliPath -Arguments @("-czf", $archivePath, "-C", $publishPath, ".")

    Write-Host "Deploying to ${ServerUser}@${ServerHost}..."
    Invoke-ScpUpload -Sources @($archivePath) -Destination "${ServerUser}@${ServerHost}:$remoteArchivePath"
    Invoke-SshCommand -Command "tar -xzf $(Quote-Sh $remoteArchivePath) -C $(Quote-Sh $RemoteAppPath) && rm -f $(Quote-Sh $remoteArchivePath)"
    $deploymentSucceeded = $true
}
finally {
    if (-not [string]::IsNullOrWhiteSpace($RemoteStartCommand)) {
        Write-Host "Starting remote application..."
        Invoke-SshCommand -Command $RemoteStartCommand
    }
}

if ($deploymentSucceeded) {
    Write-Host "Deployment complete."
}
