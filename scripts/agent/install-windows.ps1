<#
.SYNOPSIS
Installs the Download Manager agent as a Windows service on Windows 11, Windows Server Core, or
Windows Server with Desktop Experience.

.EXAMPLE
.\install-windows.ps1 -Binary .\download-manager-agent.exe
#>
param(
    [Parameter(Mandatory)] [string] $Binary,
    [int] $Port = 8765,
    # An access token to use instead of a generated one, for example from the deployment app.
    [ValidatePattern('^[A-Za-z0-9_-]{24,128}$')] [string] $Token
)
$ErrorActionPreference = 'Stop'
$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run this script from an elevated PowerShell window.' }

$root = Join-Path $env:ProgramData 'DownloadManagerAgent'
$data = Join-Path $root 'data'
New-Item -ItemType Directory -Force -Path $root, $data | Out-Null
Copy-Item -LiteralPath $Binary -Destination (Join-Path $root 'download-manager-agent.exe') -Force

$tokenFile = Join-Path $root 'token.txt'
if ($Token) {
    Set-Content -LiteralPath $tokenFile -Value $Token -NoNewline
    & icacls $tokenFile /inheritance:r /grant:r 'SYSTEM:F' 'Administrators:F' | Out-Null
}
if (-not (Test-Path -LiteralPath $tokenFile)) {
    $bytes = [byte[]]::new(32); [Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
    $token = -join ($bytes | ForEach-Object { $_.ToString('x2') })
    Set-Content -LiteralPath $tokenFile -Value $token -NoNewline
    & icacls $tokenFile /inheritance:r /grant:r 'SYSTEM:F' 'Administrators:F' | Out-Null
    Write-Host "Access token for this machine (enter it in Download Manager): $token"
}
$token = Get-Content -LiteralPath $tokenFile -Raw

$serviceKey = 'HKLM:\SYSTEM\CurrentControlSet\Services\DownloadManagerAgent'
if (-not (Get-Service -Name DownloadManagerAgent -ErrorAction SilentlyContinue)) {
    New-Service -Name DownloadManagerAgent -DisplayName 'Download Manager agent' -StartupType Automatic `
        -BinaryPathName ('"{0}"' -f (Join-Path $root 'download-manager-agent.exe')) | Out-Null
}
Set-ItemProperty -Path $serviceKey -Name Environment -Type MultiString -Value @(
    "AGENT_TOKEN=$token", "AGENT_DATA=$data", "AGENT_URLS=http://0.0.0.0:$Port")
if (-not (Get-NetFirewallRule -DisplayName 'Download Manager agent' -ErrorAction SilentlyContinue)) {
    New-NetFirewallRule -DisplayName 'Download Manager agent' -Direction Inbound -Protocol TCP -LocalPort $Port -Action Allow -Profile Private,Domain | Out-Null
}
Restart-Service -Name DownloadManagerAgent -ErrorAction SilentlyContinue
if ((Get-Service DownloadManagerAgent).Status -ne 'Running') { Start-Service DownloadManagerAgent }
Write-Host "The agent is listening on port $Port."
