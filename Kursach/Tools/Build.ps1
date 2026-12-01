param([string]$Variant, [string]$ProjectPath = (Get-Location).Path)
$ErrorActionPreference='Stop'
$root=(Get-Location).Path
$env:HHM_BUILD_ROOT=Join-Path $root "Kursach/Builds/$Variant"
[IO.Directory]::CreateDirectory($env:HHM_BUILD_ROOT) | Out-Null
$log=Join-Path $env:HHM_BUILD_ROOT 'editor.log'
$unity='C:/Program Files/Unity/Hub/Editor/6000.3.10f1/Editor/Unity.exe'
$p=Start-Process -FilePath $unity -ArgumentList @('-batchmode','-nographics','-quit','-projectPath',('"{0}"' -f $ProjectPath),'-buildTarget','Win64','-executeMethod','HHMCourseBuild.Build','-logFile',('"{0}"' -f $log)) -WindowStyle Hidden -PassThru -Wait
if ($p.ExitCode -ne 0) { Get-Content -LiteralPath $log -Tail 65; exit $p.ExitCode }
Get-ChildItem $env:HHM_BUILD_ROOT -Name