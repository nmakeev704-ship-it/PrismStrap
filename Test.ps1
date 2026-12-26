$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
[Environment]::CurrentDirectory=$PSScriptRoot
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Web.Extensions
$launcher=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$PSScriptRoot\Build\PrismStrap.exe"))
$reader=[IO.StreamReader]::new($launcher.GetManifestResourceStream('Hashes'))
$hashes=@{}
while($null -ne ($line=$reader.ReadLine())){
 $pair=$line.Split('=');$hashes[$pair[0]]=$pair[1]
}
$reader.Dispose()
$check=[Func[string,byte[]]]{
 param($path)
 $data=[IO.File]::ReadAllBytes("$PSScriptRoot\Build\$path")
 $sha=[Security.Cryptography.SHA256]::Create()
 $digest=[BitConverter]::ToString($sha.ComputeHash($data)).Replace('-','')
 $sha.Dispose()
 if($hashes[$path] -ne $digest){throw "Hash mismatch: $path"}
 return ,$data
}
$assembly=[Reflection.Assembly]::Load($check.Invoke('PrismStrap.dll'))
$null=$check.Invoke('PrismFilter.exe')
$meterType=[Reflection.Assembly]::Load($check.Invoke('Meter.exe')).GetType('Meter')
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
$type=$assembly.GetType("Prism")
$p=[Activator]::CreateInstance($type)
$flags=[Reflection.BindingFlags]'NonPublic,Instance,Static'
function Set-PrismField($key,$value){$type.GetField($key,$flags).SetValue($p,$value)}
function Read-PrismField($key){$type.GetField($key,$flags).GetValue($p)}
function Invoke-PrismTest($method,[object[]]$params=@()){$type.GetMethod($method,$flags).Invoke($p,$params)}
Set-PrismField root "$PSScriptRoot\Build\"
Set-PrismField config "$PSScriptRoot\Build\test.json"
Set-PrismField folder "$PSScriptRoot\Build"
Set-PrismField verify $check
Invoke-PrismTest Init
$settings=Read-PrismField s
$settings.nick='Player'
foreach($compact in $false,$true){
 $settings.compact=$compact
 $items=(Invoke-PrismTest Widget).Child.Children
 if($items[0] -isnot [Windows.Controls.Image] -or $items[1].Width -ne 1 -or
    $items[$(if($compact){2}else{3})].Text.Trim() -ne 'Player'){throw 'HUD logo or separator missing'}
 $settings.player=$false
 if((Invoke-PrismTest Widget).Child.Children[0] -is [Windows.Controls.Border]){throw 'Orphan HUD separator'}
 $settings.player=$true
}
$settings.compact=$false
$settings.graph=$true
$settings.session=$true
Set-PrismField fps 120
Invoke-PrismTest InvalidateWidgets
Invoke-PrismTest Refresh
$cached=(Read-PrismField preview).Child
Set-PrismField fps 146
Set-PrismField latency 53
# Read the queue itself without PowerShell enumerating its contents.
$samples=$type.GetField('history',$flags).GetValue($p)
$samples.Enqueue(120);$samples.Enqueue(146)
Set-PrismField historyRevision 1
Invoke-PrismTest Refresh
if(![object]::ReferenceEquals($cached,(Read-PrismField preview).Child)){throw 'Preview was rebuilt'}
$parts=Read-PrismField example
function Read-HudPart($name){$parts.GetType().GetField($name,$flags).GetValue($parts)}
if((Read-HudPart fps).Text.Trim() -ne '146' -or (Read-HudPart ping).Text.Trim() -ne 'Ping 53 ms' -or (Read-HudPart curve).Points.Count -ne 2){throw 'Stale HUD'}
Set-PrismField fps 0
Invoke-PrismTest Refresh
if((Read-HudPart unit).Visibility -ne 'Collapsed'){throw 'Stale FPS label'}
$settings.graph=$false;$settings.session=$false
Invoke-PrismTest InvalidateWidgets
Write-Host 'Cached FPS, ping, graph and signal loss OK'
$watermark=(Invoke-PrismTest Widget).Child.Children.Count
$settings.keys=$true
if((Invoke-PrismTest Widget).Child.Children.Count -ne $watermark){throw 'Keystrokes changed watermark'}
$board=Invoke-PrismTest KeyBoard
foreach($index in 0,3,5){Invoke-PrismTest SampleKey @($index,$true,[long]0)}
Invoke-PrismTest SampleKey @(5,$true,[long]1)
if((Read-PrismField counts)[0].Text -ne '1 CPS'){throw 'Held mouse counted twice'}
foreach($index in 1..4){
 Invoke-PrismTest SampleKey @(5,$false,[long]($index*2))
 Invoke-PrismTest SampleKey @(5,$true,[long]($index*2+1))
}
$board.Measure([Windows.Size]::new(166,196))
$board.Arrange([Windows.Rect]::new(0,0,166,196))
$board.UpdateLayout()
$bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(332,392,192,192,[Windows.Media.PixelFormats]::Pbgra32)
$bmp.Render($board)
$png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
$png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
$stream=[IO.File]::Create("$PSScriptRoot\Build\Keystrokes.png")
try{$png.Save($stream)}finally{$stream.Dispose()}
if((Read-PrismField counts)[0].Text -ne '5 CPS' -or (Read-PrismField counts)[1].Text -ne '0 CPS'){throw 'CPS mismatch'}
Invoke-PrismTest SampleKey @(5,$false,[long]($frequency+10))
if((Read-PrismField counts)[0].Text -ne '0 CPS'){throw 'CPS did not expire'}
$settings.keyX=181;$settings.keyY=256;$settings.keyScale=.85
Write-Host 'Separate Keystrokes, independent buttons and one-second CPS window OK'
Write-Host 'Normal and compact HUD logo OK'
Invoke-PrismTest LoadPlugin @('Clock.dll')
if((Read-PrismField plugins).Count -ne 1){throw "Module failed"}
$panel=Read-PrismField panel
(Read-PrismField plugins).Clear()
# Reference screenshot fixtures only. Production always reads live values.
$settings.nick=''
Set-PrismField username 'nikita25032012'
Set-PrismField fps 144
Set-PrismField latency 32
Set-PrismField error (([char]0x041E).ToString()+[char]0x0448+[char]0x0438+[char]0x0431+[char]0x043A+[char]0x0430+' ETW 3')
foreach($i in 0..12){
 Set-PrismField page ([Math]::Min(4,$i))
 if($i -ge 4){
   Set-PrismField moduleTab ($i-4)
   Set-PrismField error ''
   Set-PrismField pid 123
 }
 if($i -eq 8){Set-PrismField page 5}
 if($i -gt 8){Set-PrismField page 6; Set-PrismField centerTab ($i-9)}
 Invoke-PrismTest Layout
 $element=$panel.Content
 $element.Measure([Windows.Size]::new(1192,760))
 $element.Arrange([Windows.Rect]::new(0,0,1192,760))
 $element.UpdateLayout()
 $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(1192,760,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $bmp.Render($element)
 if($i -in 2,4,5,7,8,9){
 $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
 $imageName=@{2='Preview';4='Graphics';5='Discord';7='Effects';8='Crosshair';9='Center'}[$i]
 $stream=[IO.File]::Create("$PSScriptRoot\Build\$imageName.png")
 $png.Save($stream)
 $stream.Dispose()
 }
}
$settings.gamma=2.3
$settings.graphics=$true
$settings.discord=$true
$settings.discordId='not-an-id'
Invoke-PrismTest ValidateFeatures
if($settings.graphics -or $settings.discord -or $settings.discordId -ne '' -or $settings.gamma -ne 1.04){throw 'Settings validation failed'}
Invoke-PrismTest SetProfile @(1)
$settings.graphics=$true
$settings.discordId='123456789012345678'
Invoke-PrismTest Save
if(!(Test-Path Build\test.json)){throw 'Settings failed'}
$saved=Get-Content Build\test.json -Raw | ConvertFrom-Json
if($saved.keyX -ne 181 -or $saved.keyY -ne 256 -or $saved.keyScale -ne .85 -or $saved.x -ne 24 -or $saved.y -ne 24){throw 'Key position not independent'}
if(!$saved.graphics -or $saved.gamma -ne 1.09 -or $saved.saturation -ne 0.88 -or $saved.discordId -ne $settings.discordId -or $saved.discord){throw 'Feature persistence failed'}
Remove-Item -LiteralPath Build\test.json
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 /target:exe /out:Build\RpcSmoke.exe /r:System.Web.Extensions.dll src\DiscordPresence.cs Tests\RpcSmoke.cs
if($LASTEXITCODE){throw 'RPC test build failed'}
try {
 & .\Build\RpcSmoke.exe
 if($LASTEXITCODE){throw 'RPC test failed'}
} finally { Remove-Item -LiteralPath Build\RpcSmoke.exe }
Write-Host '7 pages, 4 module tabs, 4 center tabs, Clock and settings OK'

