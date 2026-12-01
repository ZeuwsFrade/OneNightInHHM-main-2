param(
    [Parameter(Mandatory)][ValidateSet('before','after')][string]$Variant,
    [string]$ProjectPath
)
$ErrorActionPreference = 'Stop'
$root = (Get-Location).Path
$suffix = if ($Variant -eq 'before') { '' } else { 'After' }
$project = if ($ProjectPath) { (Resolve-Path $ProjectPath).Path }
           else { Join-Path $root "Kursach/Builds/UnityBuildProject$suffix" }
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.3.10f1/Editor/Unity.exe'
$env:HHM_FRAME_DEBUGGER_OUTPUT = Join-Path $root "Kursach/Results/$Variant/frame-debugger.csv"
$log = Join-Path $root "Kursach/Builds/$Variant/frame-debugger-editor.log"
Copy-Item 'Kursach/Tools/FrameDebugger.cs' (Join-Path $project 'Assets/Editor/HHMCourseFrameDebugger.cs')
$args = '-projectPath "{0}" -force-d3d11 -executeMethod HHMCourseFrameDebugger.Start -logFile "{1}"' -f $project, $log
$startInfo = [Diagnostics.ProcessStartInfo]::new($unity, $args)
$startInfo.UseShellExecute = $false
$process = [Diagnostics.Process]::Start($startInfo)
try {
    if (!$process.WaitForExit(115000)) {
        Stop-Process -Id $process.Id
        throw "Frame Debugger timeout. See $log"
    }
    if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $env:HHM_FRAME_DEBUGGER_OUTPUT)) {
        Get-Content -LiteralPath $log -Tail 30
        throw "Frame Debugger could not capture $Variant."
    }
    (Get-Content -LiteralPath $env:HHM_FRAME_DEBUGGER_OUTPUT | Measure-Object -Line).Lines - 1
}
finally { $process.Dispose() }
