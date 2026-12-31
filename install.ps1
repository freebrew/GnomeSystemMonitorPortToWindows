<#
.SYNOPSIS
    Builds System Monitor and installs it for the current user. No admin rights needed.
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\install.ps1
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\install.ps1 -Uninstall
#>
[CmdletBinding()]
param(
    [string] $InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\SystemMonitor'),
    [switch] $StartWithWindows,
    [switch] $NoShortcut,
    [switch] $NoLaunch,
    [switch] $Uninstall
)

$ErrorActionPreference = 'Stop'

$InstallDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($InstallDir)
$exePath = Join-Path $InstallDir 'SystemMonitor.exe'
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Programs')) 'System Monitor.lnk'
$runKey = 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'

function Stop-App {
    # Only one copy can run at a time, so stop any copy before installing or removing.
    Get-Process SystemMonitor -ErrorAction SilentlyContinue | ForEach-Object {
        Stop-Process -Id $_.Id -Force
        [void] $_.WaitForExit(5000)
    }
}

function Find-DotNet {
    $candidates = @()
    $onPath = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($onPath) { $candidates += $onPath.Source }
    $candidates += Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'

    foreach ($candidate in $candidates) {
        if ((Test-Path $candidate) -and (@(& $candidate --list-sdks) -match '^10\.')) {
            return $candidate
        }
    }

    throw 'The .NET 10 SDK is required to build. Install it with: winget install Microsoft.DotNet.SDK.10'
}

if ($Uninstall) {
    Stop-App
    $startup = (Get-ItemProperty $runKey -ErrorAction SilentlyContinue).SystemMonitor
    if ($startup -and $startup.Trim('"') -eq $exePath) {
        Remove-ItemProperty $runKey -Name SystemMonitor
    }
    if (-not $NoShortcut -and (Test-Path $shortcutPath)) { Remove-Item $shortcutPath }
    if (Test-Path $exePath) { Remove-Item $exePath }
    if ((Test-Path $InstallDir) -and -not (Get-ChildItem $InstallDir -Force)) { Remove-Item $InstallDir }
    Write-Host "Removed. Settings are kept in $env:APPDATA\SystemMonitor"
    return
}

Write-Host '[1/3] Finding the .NET 10 SDK'
$dotnet = Find-DotNet

Write-Host '[2/3] Building a self-contained SystemMonitor.exe (the first run downloads packages)'
$runtime = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
$staging = Join-Path ([IO.Path]::GetTempPath()) "SystemMonitor-publish-$PID"
try {
    & $dotnet publish (Join-Path $PSScriptRoot 'SystemMonitor\SystemMonitor.csproj') `
        -c Release -r $runtime --self-contained true -p:PublishSingleFile=true -o $staging --nologo
    if ($LASTEXITCODE -ne 0) { throw "The build failed with exit code $LASTEXITCODE." }

    Write-Host "[3/3] Installing to $InstallDir"
    Stop-App
    New-Item -ItemType Directory -Force $InstallDir | Out-Null
    Copy-Item (Join-Path $staging 'SystemMonitor.exe') $exePath -Force
}
finally {
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
}

if (-not $NoShortcut) {
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $exePath
    $shortcut.WorkingDirectory = $InstallDir
    $shortcut.Save()
}

if ($StartWithWindows) {
    Set-ItemProperty $runKey -Name SystemMonitor -Value "`"$exePath`""
}

if (-not $NoLaunch) { Start-Process $exePath }

Write-Host "Installed: $exePath"
