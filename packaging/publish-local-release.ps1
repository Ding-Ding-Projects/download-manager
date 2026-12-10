$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$assetDirectory = (Resolve-Path -LiteralPath $env:RELEASE_ASSET_DIR).Path

try {
    $status = & git -C $root status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the source-tree state.' }
    if ($status) { throw 'The source tree has uncommitted changes; no release was created.' }

    $source = (& git -C $root rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the source revision.' }
    $remote = & git -C $root ls-remote origin refs/heads/main
    if ($LASTEXITCODE -ne 0) { throw 'Could not read origin/main.' }
    $remoteSha = ($remote -split '\s+')[0]
    if ($source -ne $remoteSha) { throw 'Local HEAD does not match origin/main; no release was created.' }
    if (-not (Get-Command gh.exe -ErrorAction SilentlyContinue)) { throw 'GitHub CLI is required for local release publication.' }
    & gh auth status *> $null
    if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not authenticated; no release was created.' }

    $assets = @((Join-Path $assetDirectory 'Setup.exe'), (Join-Path $assetDirectory 'RELEASES'))
    $assets += @(Get-ChildItem -LiteralPath $assetDirectory -Filter '*.nupkg' -File | ForEach-Object FullName)
    if (-not (Test-Path -LiteralPath $assets[0] -PathType Leaf) -or -not (Test-Path -LiteralPath $assets[1] -PathType Leaf) -or $assets.Count -lt 3) {
        throw 'The Squirrel.Windows output is missing Setup.exe, RELEASES, or a NuGet package.'
    }

    $version = $env:DOWNLOAD_MANAGER_VERSION
    $tag = "v$version"
    $completed = [DateTimeOffset]::UtcNow
    $started = [DateTimeOffset]::Parse($env:BUILD_STARTED_UTC).ToUniversalTime()
    $duration = $completed - $started
    $durationText = '{0:00}:{1:00}:{2:00}' -f [math]::Floor($duration.TotalHours), $duration.Minutes, $duration.Seconds
    $hash = (Get-FileHash -LiteralPath $assets[0] -Algorithm SHA256).Hash.ToLowerInvariant()
    $tracked = & git -C $root ls-files
    $lineCount = 0L
    foreach ($relativePath in $tracked) {
        $path = Join-Path $root $relativePath
        if (Test-Path -LiteralPath $path -PathType Leaf) {
            $lineCount += (Get-Content -LiteralPath $path | Measure-Object -Line).Lines
        }
    }

    $notesPath = Join-Path $assetDirectory 'release-notes.md'
    @(
        "# Download Manager $version",
        '',
        "- Source: ``$source``",
        "- Tracked source lines: $lineCount",
        "- Setup.exe SHA-256: ``$hash``",
        '- The Squirrel.Windows installer is unsigned and may trigger an unknown-publisher warning.',
        '',
        "Workflow started: $($started.ToString('o'))",
        "Workflow completed: $($completed.ToString('o'))",
        "Workflow duration: $durationText"
    ) | Set-Content -LiteralPath $notesPath -Encoding utf8

    & gh release create $tag @assets --title "Download Manager $version" --notes-file $notesPath --target $source
    if ($LASTEXITCODE -ne 0) { throw "Could not publish normal release $tag." }
    $raw = & gh release view $tag --json isDraft,isPrerelease,tagName,targetCommitish,assets
    if ($LASTEXITCODE -ne 0) { throw "Could not read release $tag back." }
    $release = $raw | ConvertFrom-Json
    if ($release.isDraft -or $release.isPrerelease -or $release.tagName -ne $tag -or $release.targetCommitish -ne $source) {
        throw "Release $tag does not match the intended normal release and source revision."
    }
    $expected = @($assets | ForEach-Object { Split-Path $_ -Leaf })
    $actual = @($release.assets | ForEach-Object name)
    foreach ($name in $expected) { if ($name -notin $actual) { throw "Release asset is missing from readback: $name" } }
    Write-Output "Published $tag from $source. Setup.exe SHA-256: $hash. Unsigned Squirrel.Windows package."
}
catch {
    [Console]::Error.WriteLine("[release] $($_.Exception.Message)")
    exit 1
}
