$ErrorActionPreference = 'Stop'

$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$manifestPath = Join-Path $repositoryRoot 'vendor\jdownloader-svn-r54297-external-assets.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$svnCommand = Get-Command svn -ErrorAction SilentlyContinue
if (-not $svnCommand) {
    throw 'The Subversion command-line client is required to restore the two external source files.'
}

$vendorRoot = [IO.Path]::GetFullPath((Join-Path $repositoryRoot 'vendor\jdownloader'))
$vendorPrefix = $vendorRoot.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$temporaryPrefix = $temporaryRoot.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$temporaryDirectory = Join-Path $temporaryRoot ('jdownloader-source-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporaryDirectory | Out-Null

try {
    foreach ($asset in $manifest.files) {
        $targetPath = [IO.Path]::GetFullPath((Join-Path $repositoryRoot ($asset.path -replace '/', [IO.Path]::DirectorySeparatorChar)))
        if (-not $targetPath.StartsWith($vendorPrefix, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Source asset path escapes vendor/jdownloader: $($asset.path)"
        }

        if (Test-Path -LiteralPath $targetPath) {
            $existing = Get-Item -LiteralPath $targetPath
            $existingHash = (Get-FileHash -LiteralPath $targetPath -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($existing.Length -eq [long]$asset.sizeBytes -and $existingHash -eq $asset.sha256) {
                Write-Output "Already present: $($asset.svnPath)"
                continue
            }
            throw "Refusing to overwrite a file that does not match the pinned source: $($asset.svnPath)"
        }

        $temporaryFile = Join-Path $temporaryDirectory ([Guid]::NewGuid().ToString('N'))
        $sourceUrl = $manifest.svnRepository.TrimEnd('/') + '/' + $asset.svnPath
        & $svnCommand.Source export --non-interactive --revision $manifest.revision $sourceUrl $temporaryFile
        if ($LASTEXITCODE -ne 0) {
            throw "SVN export exited with code $LASTEXITCODE for $($asset.svnPath)"
        }

        $downloaded = Get-Item -LiteralPath $temporaryFile
        $downloadedHash = (Get-FileHash -LiteralPath $temporaryFile -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($downloaded.Length -ne [long]$asset.sizeBytes -or $downloadedHash -ne $asset.sha256) {
            throw "Downloaded source did not match its pinned size and SHA-256: $($asset.svnPath)"
        }

        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $targetPath) | Out-Null
        Move-Item -LiteralPath $temporaryFile -Destination $targetPath
        Write-Output "Restored $($asset.svnPath): $($asset.sizeBytes) bytes, SHA-256 $($asset.sha256)"
    }
}
finally {
    $resolvedTemporaryDirectory = [IO.Path]::GetFullPath($temporaryDirectory)
    if ($resolvedTemporaryDirectory.StartsWith($temporaryPrefix, [StringComparison]::OrdinalIgnoreCase) -and
        (Test-Path -LiteralPath $resolvedTemporaryDirectory)) {
        Remove-Item -LiteralPath $resolvedTemporaryDirectory -Recurse -Force
    }
}
