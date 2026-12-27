$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
[Environment]::CurrentDirectory=$PSScriptRoot
$exe=Join-Path $PSScriptRoot 'Build\PrismStrap.exe'
function Check-Mode($mode,$expected){
 try {
 $process=Start-Process -FilePath $exe -ArgumentList $mode -PassThru
 if(!$process.WaitForExit(60000)){$process.Kill();throw "Timeout: $mode"}
 if($process.ExitCode -ne $expected){
   Get-Content "$env:LOCALAPPDATA\PrismStrap\error.log" -ErrorAction SilentlyContinue
   throw "$mode failed: $($process.ExitCode)"
 }
 }finally{
   if($mode -eq '--test-loader' -and (Test-Path .stage\loader-test.log)){Get-Content .stage\loader-test.log}
 }
}
Check-Mode '--meter' 87
Check-Mode '--filter' 87
Check-Mode "--test" 0
Write-Host "Embedded Clock, Direct3D 11 and 5 ImGui pages and expanded cards, cross-thread HUD mouse routing and capture release OK"
Check-Mode "--test-loader" 0
if($env:PRISM_TEST_PREVIEWS){
 Add-Type -AssemblyName System.Drawing
 $bitmap=[Drawing.Bitmap]::new("$PSScriptRoot\.stage\Page-Loader.png")
 try{
   $bright=0
   for($y=0;$y -lt $bitmap.Height;$y+=5){
     for($x=0;$x -lt $bitmap.Width;$x+=5){
       if($bitmap.GetPixel($x,$y).GetBrightness() -gt .65){$bright++}
     }
   }
   if($bright -lt 100 -or $bright -gt ($bitmap.Width*$bitmap.Height/50)){throw 'Blank WebView2 preview'}
 }finally{$bitmap.Dispose()}
}
Write-Host "WebView2 launch, stop, relaunch and stop OK"
$meterType=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$PSScriptRoot\.stage\Engine.exe")).GetType('Meter')
$static=[Reflection.BindingFlags]'NonPublic,Static'
$meterType.GetField('pid',$static).SetValue($null,123)
$record=[Runtime.InteropServices.Marshal]::AllocHGlobal(160)
try {
 [Runtime.InteropServices.Marshal]::Copy([byte[]]::new(160),0,$record,160)
 [Runtime.InteropServices.Marshal]::WriteInt16($record,40,42)
 [Runtime.InteropServices.Marshal]::WriteInt16($record,86,16)
 [Runtime.InteropServices.Marshal]::WriteIntPtr($record,96,[IntPtr]::Add($record,112))
 $now=[Diagnostics.Stopwatch]::GetTimestamp()
 $frequency=[Diagnostics.Stopwatch]::Frequency
 foreach($index in 0..65){
  [Runtime.InteropServices.Marshal]::WriteInt32($record,12,[int]$(if($index -eq 61){456}else{123}))
  [Runtime.InteropServices.Marshal]::WriteInt64($record,16,[long]($now+($index-60)*$frequency/60))
  if($index -gt 60){
   [Runtime.InteropServices.Marshal]::WriteInt64($record,16,[long]$now)
  }
  [Runtime.InteropServices.Marshal]::WriteInt32($record,120,[int]($index -eq 62))
  [Runtime.InteropServices.Marshal]::WriteInt64($record,112,[long]($index -gt 62))
  $meterType.GetMethod('OnFrame',$static).Invoke($null,@($record))
 }
 $rate=$meterType.GetMethod('Rate',$static).Invoke($null,@($now))
 if($rate -ne 60){throw "Frame filter failed: $rate"}
 Write-Host 'DXGI event filtering and 60 FPS window OK'
}finally{[Runtime.InteropServices.Marshal]::FreeHGlobal($record)}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /target:exe /out:Build\RpcSmoke.exe /r:System.Web.Extensions.dll src\DiscordPresence.cs Tests\RpcSmoke.cs
if($LASTEXITCODE){throw 'RPC test build failed'}
try {
 & .\Build\RpcSmoke.exe
 if($LASTEXITCODE){throw 'RPC test failed'}
} finally { Remove-Item -LiteralPath Build\RpcSmoke.exe }

# Validate both containers using synthetic frames only.
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System.Runtime.WindowsRuntime','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks')|ForEach-Object{"/r:$framework\$_.dll"}
$refs+=@('Graphics','Foundation','Media','Storage')|ForEach-Object{"/r:$env:windir\System32\WinMetadata\Windows.$_.winmd"}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /target:exe /out:.stage\ReplaySmoke.exe /r:System.Drawing.dll @refs src\ClipExport.cs src\ReplayMovie.cs Tests\ReplaySmoke.cs
if($LASTEXITCODE){throw 'Replay test build failed'}
& .\.stage\ReplaySmoke.exe
if($LASTEXITCODE){throw 'Replay test failed'}
