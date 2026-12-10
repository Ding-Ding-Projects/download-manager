$ErrorActionPreference = 'Stop'
$now = [DateTimeOffset]::UtcNow
$date = $now.ToString('yyyyMMdd')
$milliseconds = [int]$now.TimeOfDay.TotalMilliseconds
$epoch = [DateTimeOffset]::new(2020, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
$packageBuild = [int]($now.ToUnixTimeSeconds() - $epoch.ToUnixTimeSeconds())
Write-Output ("{0}.{1}.{2}" -f $date, $milliseconds, $packageBuild)
