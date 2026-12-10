$ErrorActionPreference = 'Stop'
$now = [DateTimeOffset]::UtcNow
$date = $now.ToString('yyyyMMdd')
$milliseconds = [int]$now.TimeOfDay.TotalMilliseconds
Write-Output ("{0}.{1}" -f $date, $milliseconds)
