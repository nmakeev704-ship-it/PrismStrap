$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$csc="$framework\csc.exe"
$refs=@('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object {"$framework\WPF\$_.dll"}
$refs+="$framework\System.Xaml.dll"
$winrt=@("$framework\System.Runtime.WindowsRuntime.dll","$framework\System.Runtime.dll","$framework\System.Runtime.InteropServices.WindowsRuntime.dll","$env:windir\System32\WinMetadata\Windows.Graphics.winmd","$env:windir\System32\WinMetadata\Windows.Foundation.winmd")
foreach($item in @($csc)+$refs+$winrt) {
 if(!(Test-Path -LiteralPath $item)){throw "Missing $item. Install or repair .NET Framework 4.8 x64."}
}
New-Item -ItemType Directory -Force Build,Build\Modules | Out-Null
function Compile-Prism($output,$kind,[string[]]$sources,$extra=@()){
 Write-Host "Building $output"
 & $csc /nologo /codepage:65001 /optimize+ /platform:x64 "/target:$kind" "/out:Build\$output" @extra @sources
 if($LASTEXITCODE){throw "Compilation failed: $output"}
}
Compile-Prism 'Meter.exe' winexe 'src\Meter.cs'
Compile-Prism 'PrismFilter.exe' winexe @('src\Filter.cs','src\GradeDevice.cs') (@('/resource:src\Grade.hlsl,Grade.hlsl')+@($winrt | ForEach-Object {"/r:$_"}))
Compile-Prism 'PrismStrap.dll' library @('src\Hud.cs','src\Panel.cs','src\Features.cs','src\Extras.cs','src\Keystrokes.cs','src\DiscordPresence.cs') (@("/r:$env:windir\System32\WinMetadata\Windows.Media.winmd","/r:$env:windir\System32\WinMetadata\Windows.Foundation.winmd","/r:$framework\System.Runtime.WindowsRuntime.dll","/r:$framework\System.Runtime.dll","/r:$framework\System.Runtime.InteropServices.WindowsRuntime.dll","/r:$framework\System.Threading.Tasks.dll",'/r:Microsoft.CSharp.dll','/r:System.Web.Extensions.dll','/resource:Assets\Logo.png,Logo.png','/resource:Assets\PrismStrap.ico,Launcher.ico')+@($refs | ForEach-Object {"/r:$_"}))
$files=@('PrismStrap.dll','Meter.exe','PrismFilter.exe')
foreach($file in Get-ChildItem Modules -Filter '*.cs' -File){
 if($file.BaseName -notmatch '^[a-zA-Z0-9_-]+$'){throw "Invalid module name: $file"}
 $out="Modules\$($file.BaseName).dll"
 Compile-Prism $out library $file.FullName
 $files+=$out
}
$sha=[System.Security.Cryptography.SHA256]::Create()
$files | ForEach-Object { "$_="+[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes("$PSScriptRoot\Build\$_"))).Replace('-','') } | Set-Content Build\Hashes.txt -Encoding Ascii
$sha.Dispose()
Compile-Prism 'PrismStrap.exe' winexe 'src\Launcher.cs' @('/resource:Build\Hashes.txt,Hashes','/r:System.Windows.Forms.dll','/win32icon:Assets\PrismStrap.ico')

