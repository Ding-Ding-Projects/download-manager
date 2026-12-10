$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$requiredSdk = '10.0.404'

function Get-SdkRoot([string] $dotnetPath) {
    $sdks = & $dotnetPath --list-sdks 2>$null
    if ($LASTEXITCODE -ne 0) { return $null }
    if (-not ($sdks | Where-Object { $_ -match ('^' + [regex]::Escape($requiredSdk) + '\s') })) { return $null }
    return Split-Path -Parent $dotnetPath
}

try {
    $candidate = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($candidate) {
        $existingRoot = Get-SdkRoot $candidate.Source
        if ($existingRoot) {
            [Console]::Out.WriteLine($existingRoot)
            exit 0
        }
    }

    $installRoot = Join-Path $env:LOCALAPPDATA 'DownloadManager\toolchain\dotnet'
    $dotnetPath = Join-Path $installRoot 'dotnet.exe'
    if ((Test-Path -LiteralPath $dotnetPath) -and (Get-SdkRoot $dotnetPath)) {
        [Console]::Out.WriteLine($installRoot)
        exit 0
    }

    $bootstrapPath = Join-Path $env:TEMP ('dotnet-install-' + [guid]::NewGuid().ToString('N') + '.ps1')
    try {
        Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $bootstrapPath -UseBasicParsing
        $signature = Get-AuthenticodeSignature -LiteralPath $bootstrapPath
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Microsoft Corporation') {
            throw 'The official .NET installer signature did not validate as Microsoft-signed.'
        }
        & $bootstrapPath -Version $requiredSdk -InstallDir $installRoot -NoPath | Out-Null
        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $dotnetPath)) {
            throw "The official .NET installer did not provide SDK $requiredSdk."
        }
        if (-not (Get-SdkRoot $dotnetPath)) { throw "SDK $requiredSdk is not listed by the installed dotnet.exe." }
        [Console]::Out.WriteLine($installRoot)
    }
    finally {
        Remove-Item -LiteralPath $bootstrapPath -Force -ErrorAction SilentlyContinue
    }
}
catch {
    [Console]::Error.WriteLine("[dependency] .NET SDK ${requiredSdk}: $($_.Exception.Message)")
    exit 1
}
