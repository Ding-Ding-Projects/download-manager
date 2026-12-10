param(
    [Parameter(Mandatory = $true)][string] $Root,
    [Parameter(Mandatory = $true)][string] $Artifacts
)

$ErrorActionPreference = 'Stop'
$resolvedRoot = (Resolve-Path -LiteralPath $Root).Path
$resolvedArtifacts = [IO.Path]::GetFullPath($Artifacts)
$rootPrefix = $resolvedRoot.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$source = Join-Path $resolvedArtifacts 'publish'
$target = Join-Path $resolvedArtifacts 'installer-stage'
$squirrelOutput = Join-Path $resolvedArtifacts 'squirrel'
$artifactPrefix = $resolvedArtifacts.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar

if (-not $resolvedArtifacts.StartsWith((Join-Path $rootPrefix 'packaging\artifacts'), [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Build output must stay inside packaging/artifacts.'
}

if (-not (Test-Path -LiteralPath (Join-Path $source 'DownloadManager.App.exe') -PathType Leaf)) {
    throw 'The WPF publish output is missing.'
}
if (Test-Path -LiteralPath $target) {
    $resolvedTarget = (Resolve-Path -LiteralPath $target).Path
    if (-not $resolvedTarget.StartsWith($artifactPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Installer staging path escaped the build output directory.'
    }
    Remove-Item -LiteralPath $resolvedTarget -Recurse -Force
}
if (Test-Path -LiteralPath $squirrelOutput) {
    $resolvedSquirrelOutput = (Resolve-Path -LiteralPath $squirrelOutput).Path
    if (-not $resolvedSquirrelOutput.StartsWith($artifactPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Squirrel output path escaped the build output directory.'
    }
    Remove-Item -LiteralPath $resolvedSquirrelOutput -Recurse -Force
}
New-Item -ItemType Directory -Path $target | Out-Null
Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $target -Recurse -Force

$extension = Join-Path $resolvedRoot 'extension'
if (Test-Path -LiteralPath $extension -PathType Container) {
    $extensionTarget = Join-Path $target 'extension'
    New-Item -ItemType Directory -Path $extensionTarget -Force | Out-Null
    Get-ChildItem -LiteralPath $extension -Force | Copy-Item -Destination $extensionTarget -Recurse -Force
}
