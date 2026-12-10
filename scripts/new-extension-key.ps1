<#
.SYNOPSIS
Creates the stable signing key for the browser extension and stores it as the
EXTENSION_CRX_KEY repository secret, so every release keeps the same extension ID.

.DESCRIPTION
Run once from the repository root with the GitHub CLI signed in (gh auth login) and
OpenSSL on PATH (Git for Windows includes it). The private key goes straight to the
secret and is then deleted; it is never written into the repository.
#>
param([string] $Repository = 'Ding-Ding-Projects/download-manager')

$ErrorActionPreference = 'Stop'
$existing = gh secret list --repo $Repository | Select-String -Pattern '^EXTENSION_CRX_KEY\b'
if ($existing) {
    Write-Output 'EXTENSION_CRX_KEY already exists. Replacing it changes the extension ID; delete the secret first if that is intended.'
    exit 0
}
$key = Join-Path ([IO.Path]::GetTempPath()) ("extension-key-" + [Guid]::NewGuid().ToString('N') + '.pem')
try {
    openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out $key
    if ($LASTEXITCODE -ne 0) { throw 'OpenSSL could not create the key.' }
    Get-Content -LiteralPath $key -Raw | gh secret set EXTENSION_CRX_KEY --repo $Repository
    if ($LASTEXITCODE -ne 0) { throw 'Could not store the EXTENSION_CRX_KEY secret.' }
    Write-Output 'EXTENSION_CRX_KEY is set. The next release signs the extension with a stable ID.'
}
finally {
    if (Test-Path -LiteralPath $key) { Remove-Item -LiteralPath $key -Force }
}
