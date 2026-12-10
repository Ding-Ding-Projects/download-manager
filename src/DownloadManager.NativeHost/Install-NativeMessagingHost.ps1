param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[a-p]{32}$')]
    [string] $ExtensionId,

    [Parameter(Mandatory = $true)]
    [ValidateScript({ Test-Path -LiteralPath $_ -PathType Leaf })]
    [string] $HostExecutable
)

$ErrorActionPreference = 'Stop'
$hostPath = (Resolve-Path -LiteralPath $HostExecutable).Path
$registrationDirectory = Join-Path $env:LOCALAPPDATA 'DownloadManager\NativeMessaging'
$manifestPath = Join-Path $registrationDirectory 'com.dingdingprojects.download_manager.json'
$registryPath = 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.dingdingprojects.download_manager'

New-Item -ItemType Directory -Path $registrationDirectory -Force | Out-Null
$manifest = [ordered]@{
    name = 'com.dingdingprojects.download_manager'
    description = 'Download Manager browser handoff'
    path = $hostPath
    type = 'stdio'
    allowed_origins = @("chrome-extension://$ExtensionId/")
}
$json = $manifest | ConvertTo-Json -Depth 4
Set-Content -LiteralPath $manifestPath -Value $json -Encoding utf8NoBOM
New-Item -Path $registryPath -Force | Out-Null
Set-Item -LiteralPath $registryPath -Value $manifestPath

Write-Output 'Native messaging is registered for the selected Chrome extension.'
