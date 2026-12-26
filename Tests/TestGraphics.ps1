$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$net="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$win="$env:windir\System32\WinMetadata"
New-Item -ItemType Directory -Force Build | Out-Null
& "$net\csc.exe" /nologo /codepage:65001 /optimize+ /platform:x64 /target:exe /out:Build\FilterSmoke.exe /main:FilterSmoke /r:System.Windows.Forms.dll /r:System.Drawing.dll /resource:src\Grade.hlsl,Grade.hlsl "/r:$net\System.Runtime.WindowsRuntime.dll" "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" "/r:$win\Windows.Graphics.winmd" "/r:$win\Windows.Foundation.winmd" src\Filter.cs src\GradeDevice.cs Tests\FilterSmoke.cs
if($LASTEXITCODE){throw 'Filter test build failed'}
try {
    & .\Build\FilterSmoke.exe
    if($LASTEXITCODE){throw 'Unable to confirm the displayed gray value. Keep the card visible and try again.'}
} finally { Remove-Item -LiteralPath Build\FilterSmoke.exe }
