# Sword-snap sweep, remote side: one process per bout (pair x seed), low priority, fixed parallelism. ASCII only (PowerShell 5.1). Called by remote-sweep.sh.
param([string]$Exe, [string]$Out, [string]$Pairs, [string]$Seeds, [int]$Jobs = 10)
New-Item -ItemType Directory -Force $Out | Out-Null
$work = foreach ($s in $Seeds.Split(',')) { foreach ($p in $Pairs.Split(',')) { , @($p, $s) } }
$running = @()
foreach ($w in $work) {
    while (@($running | Where-Object { -not $_.HasExited }).Count -ge $Jobs) { Start-Sleep -Milliseconds 500 }
    $red, $blue = $w[0].Split(':')
    $name = "${red}_${blue}"
    $a = "tvscout --red-char $red --blue-char $blue --rounds 2 --break 25 --org vfc --seeds $($w[1]) --hitlog $Out\$name"
    $q = Start-Process -FilePath $Exe -ArgumentList $a -NoNewWindow -PassThru -RedirectStandardOutput "$Out\${name}_$($w[1]).log" -RedirectStandardError "$Out\${name}_$($w[1]).err"
    $null = $q.Handle
    try { $q.PriorityClass = 'BelowNormal' } catch { }
    $running += $q
}
$running | ForEach-Object { $_.WaitForExit() }
"done $(@($running).Count) bouts, failed $(@($running | Where-Object { $_.ExitCode -ne 0 }).Count)"
