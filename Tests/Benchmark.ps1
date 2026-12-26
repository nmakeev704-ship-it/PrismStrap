# End-to-end startup and rendering of all ImGui pages, including CLR and GPU setup.
$ErrorActionPreference='Stop'
$exe=Join-Path (Split-Path -Parent $PSScriptRoot) 'Build\PrismStrap.exe'
foreach($n in 1..4){
 $timer=[Diagnostics.Stopwatch]::StartNew()
 $p=Start-Process $exe -ArgumentList '--test' -PassThru
 if(!$p.WaitForExit(30000)){$p.Kill();throw 'Render test timeout'}
 if($p.ExitCode){throw "Render test failed: $($p.ExitCode)"}
 "Startup and all pages: $($timer.ElapsedMilliseconds) ms"
}
