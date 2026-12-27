$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$vswhere="${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Install Visual Studio 2022 Desktop development with C++'}
& "$vs\Common7\Tools\Launch-VsDevShell.ps1" -Arch amd64 -HostArch amd64 -SkipAutomaticLocation
Set-Location -LiteralPath $PSScriptRoot
New-Item -ItemType Directory -Force .stage,Build | Out-Null
$version=$env:PRISM_BUILD_VERSION
if(!$version){
 $version='2.1.4'
 if((Get-Command git -ErrorAction SilentlyContinue) -and ((Test-Path "$PSScriptRoot\.git") -or (Test-Path "$PSScriptRoot\..\..\.git"))){
  $latest=git tag --merged HEAD --sort=-v:refname --list 'v2.1.*' | Where-Object {$_ -match '^v2\.1\.[0-9]+$'} | Select-Object -First 1
  if($latest -and ([version]$latest.Substring(1) -gt [version]$version)){$version=$latest.Substring(1)}
 }
}
if($version -notmatch '\A[0-9]+\.[0-9]+\.[0-9]+\z'){throw 'Invalid build version'}
$appId=''
if(Test-Path src\DiscordApplicationId.txt){
 $appId=[IO.File]::ReadAllText("$PSScriptRoot\src\DiscordApplicationId.txt").Trim()
 [uint64]$parsedId=0
 if($appId -notmatch '\A[1-9][0-9]{16,19}\z' -or ![uint64]::TryParse($appId,[ref]$parsedId)){throw 'Invalid Discord Application ID'}
}
"partial class Engine { const string BuildVersion=""$version"", DefaultApplicationId=""$appId""; }" | Set-Content .stage\Identity.cs -Encoding Ascii
[IO.File]::WriteAllText("$PSScriptRoot\.stage\loader.html",[IO.File]::ReadAllText("$PSScriptRoot\native\loader.html").Replace('{{VERSION}}',$version))
function Fetch-PrismDependency($name,$url,$check) {
 $path=".stage\$name"
 if(Test-Path "$path\$check"){return}
 Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$path.zip"
 Expand-Archive "$path.zip" -DestinationPath $path -Force
 if(!(Test-Path "$path\$check")){throw "Invalid dependency: $name"}
}
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
Fetch-PrismDependency webview-1.0.2903.40 https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg build\native\include\WebView2.h
Fetch-PrismDependency imgui-1.91.9b https://github.com/ocornut/imgui/archive/refs/tags/v1.91.9b.zip imgui-1.91.9b\imgui.cpp
Fetch-PrismDependency json-3.11.3 https://github.com/nlohmann/json/releases/download/v3.11.3/include.zip include\nlohmann\json.hpp
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$csc="$framework\csc.exe"
$refs=@('System.Runtime.WindowsRuntime','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks')|ForEach-Object{"/r:$framework\$_.dll"}
$refs+=@('Graphics','Foundation','Media','Storage')|ForEach-Object{"/r:$env:windir\System32\WinMetadata\Windows.$_.winmd"}
$hashes=@()
foreach($file in Get-ChildItem Modules -Filter '*.cs' -File){
 if($file.BaseName -notmatch '^[a-zA-Z0-9_-]+$'){throw "Invalid module name: $file"}
 $out=".stage\$($file.BaseName).dll"
 & $csc /nologo /codepage:65001 /optimize+ /platform:x64 /target:library "/out:$out" $file.FullName
 if($LASTEXITCODE){throw 'Module build failed'}
 $hashes+="$($file.BaseName).dll=$((Get-FileHash -Algorithm SHA256 $out).Hash)"
 $refs+="/resource:$out,Modules.$($file.BaseName).dll"
}
$hashes | Set-Content .stage\modules.txt -Encoding Ascii
$refs+='/resource:.stage\modules.txt,ModuleHashes'
& $csc /nologo /codepage:65001 /optimize+ /platform:x64 /target:exe /main:Engine /r:System.Drawing.dll /out:.stage\Engine.exe /r:Microsoft.CSharp.dll /r:System.Web.Extensions.dll /resource:src\Grade.hlsl,Grade.hlsl @refs .stage\Identity.cs src\*.cs
if($LASTEXITCODE){throw 'Engine build failed'}
$web='.stage\webview-1.0.2903.40\build\native'
$img='.stage\imgui-1.91.9b\imgui-1.91.9b'
$cpp=@('imgui','imgui_widgets','imgui_tables','imgui_draw','backends\imgui_impl_win32','backends\imgui_impl_dx11')|ForEach-Object{"$img\$_.cpp"}
& rc.exe /nologo /fo .stage\resources.res native\resources.rc
if($LASTEXITCODE){throw 'Resources failed'}
& cl.exe /nologo /std:c++17 /EHsc /MT /O2 /utf-8 /DUNICODE /D_UNICODE /DNOMINMAX "/I$web\include" "/I$img" /I.stage\json-3.11.3\include "/I$framework" /Fo.stage\ native\*.cpp @cpp .stage\resources.res "$web\x64\WebView2LoaderStatic.lib" d3d11.lib dcomp.lib dxgi.lib dwmapi.lib windowscodecs.lib ole32.lib oleaut32.lib shlwapi.lib shell32.lib user32.lib gdi32.lib advapi32.lib version.lib mscoree.lib comsuppw.lib /link /SUBSYSTEM:WINDOWS /OUT:.stage\PrismStrap.exe
if($LASTEXITCODE){throw "Native build failed"}
Copy-Item .stage\PrismStrap.exe Build\PrismStrap.exe -Force
