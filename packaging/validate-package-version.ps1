param(
    [Parameter(Mandatory = $true)]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$parts = $Version.Split('.')
if ($parts.Count -ne 3) {
    Write-Error 'The Squirrel package version must contain exactly three numeric components.'
    exit 1
}

foreach ($part in $parts) {
    if ($part -notmatch '^(0|[1-9][0-9]*)$') {
        Write-Error 'The Squirrel package version must contain exactly three numeric components.'
        exit 1
    }

    $value = [decimal]::Parse($part, [Globalization.CultureInfo]::InvariantCulture)
    if ($value -gt [int]::MaxValue) {
        Write-Error 'Each Squirrel package version component must fit in a signed 32-bit integer.'
        exit 1
    }
}
