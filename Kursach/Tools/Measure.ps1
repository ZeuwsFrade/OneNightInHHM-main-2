param(
    [Parameter(Mandatory)][ValidateSet('before','after')][string]$Variant,
    [ValidateSet('all','release','diagnostic','snap','gc','micro')][string]$Mode = 'all'
)
$ErrorActionPreference = 'Stop'
$root = (Get-Location).Path
$builds = Join-Path $root "Kursach/Builds/$Variant"
$results = Join-Path $root "Kursach/Results/$Variant"
$quote = { param($value) '"{0}"' -f $value }

function Invoke-Run([string]$build, [string]$name, [string]$evidence) {
    $directory = Join-Path $results $name
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    $exe = Join-Path $builds "$build/HHM.exe"
    $log = Join-Path $directory 'player.log'
    $args = @('-force-d3d11','-screen-width','1920','-screen-height','1080','-screen-fullscreen','0',
        '-logFile', (& $quote $log), '-hhm-benchmark', (& $quote $directory), '-hhm-evidence', $evidence)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    foreach ($oldName in 'first-frame.flag','run.txt','failed.txt','interaction-gc.csv') {
        $oldPath = Join-Path $directory $oldName
        if (Test-Path -LiteralPath $oldPath) { Remove-Item -LiteralPath $oldPath }
    }
    $startInfo = [Diagnostics.ProcessStartInfo]::new($exe, ($args -join ' '))
    $startInfo.WorkingDirectory = Split-Path $exe
    $startInfo.UseShellExecute = $false
    $process = [Diagnostics.Process]::Start($startInfo)
    try {
        $startupMs = $null
        while (!$process.HasExited) {
            if ($null -eq $startupMs -and (Test-Path -LiteralPath (Join-Path $directory 'first-frame.flag'))) {
                $startupMs = $clock.Elapsed.TotalMilliseconds
            }
            if ($process.WaitForExit(5)) { break }
            if ($clock.Elapsed.TotalSeconds -gt 145) {
                Stop-Process -Id $process.Id
                throw "Player timeout. See $log"
            }
        }
        $resultFile = if ($evidence -eq 'micro') { 'interaction-gc.csv' } else { 'run.txt' }
        if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath (Join-Path $directory $resultFile))) {
            Get-Content -LiteralPath $log -Tail 30
            throw "Player measurement failed for $Variant/$name (exit $($process.ExitCode))."
        }
        if ($evidence -eq 'micro') {
            $cases = Import-Csv (Join-Path $directory $resultFile)
            if ($cases.Count -ne 3 -or ($cases | Where-Object behavior_ok -ne 'True')) {
                throw "Interaction or GC calibration failed in $Variant/$name."
            }
            $cases
            return
        }
        $frames = Get-Content -LiteralPath (Join-Path $directory 'frames.csv') -TotalCount 101 | ConvertFrom-Csv
        if (!($frames | Where-Object { [int]$_.draw_calls -gt 0 })) {
            throw "Unity rendered no frames in the first 100 samples of $Variant/$name. See $log"
        }
        if ($null -ne $startupMs) {
            $startupMs.ToString('F3', [Globalization.CultureInfo]::InvariantCulture) |
                Set-Content -LiteralPath (Join-Path $directory 'process-start-ms.txt')
        }
        $run = Get-Content -LiteralPath (Join-Path $directory 'run.txt')
        if ($run -notcontains 'torch=enabled') {
            throw "$Variant/$name was built with an older benchmark route."
        }
        $run | Where-Object { $_ -match 'development|resolution|api|scene_first_frame' }
        if ($evidence -eq 'snap' -and !(Test-Path -LiteralPath (Join-Path $directory 'sample-scene.snap'))) {
            Write-Warning "Memory snapshot unavailable. See $log"
        }
    }
    finally { $process.Dispose() }
}

if ($Mode -in 'all','release') {
    $files = Get-ChildItem (Join-Path $builds 'release') -File -Recurse |
        Where-Object FullName -NotMatch '_BurstDebugInformation_DoNotShip|BackUpThisFolder_ButDontShipItWithYourGame|\.pdb$'
    [IO.Directory]::CreateDirectory($results) | Out-Null
    $files | ForEach-Object {
        [pscustomobject]@{ path = $_.FullName.Substring((Join-Path $builds 'release').Length + 1); bytes = $_.Length }
    } | Sort-Object path | Export-Csv (Join-Path $results 'release-build-files.csv') -NoTypeInformation
    foreach ($number in 1..3) { Invoke-Run 'release' "release-$number" '0' }
}
if ($Mode -in 'all','diagnostic') { Invoke-Run 'diagnostic' 'diagnostic' '1' }
if ($Mode -in 'all','snap') { Invoke-Run 'diagnostic' 'memory' 'snap' }
if ($Mode -in 'all','gc') {
    foreach ($number in 1..3) { Invoke-Run 'diagnostic' "gc-$number" '0' }
}
if ($Mode -in 'all','micro') { Invoke-Run 'diagnostic' 'interaction' 'micro' }
