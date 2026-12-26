param([int]$ParentId,[switch]$TestOnly)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$stage=Join-Path $PSScriptRoot ('.stage\update-'+[Guid]::NewGuid().ToString('N'))
$backup=Join-Path $stage 'previous'
$installed=@()
try{
 if($ParentId){Wait-Process -Id $ParentId -Timeout 10 -ErrorAction SilentlyContinue}
 New-Item -ItemType Directory -Force $backup | Out-Null
 Copy-Item src,native,Tests,Assets,Modules,Test.ps1,Build.ps1 -Destination $stage -Recurse
 & "$PSHOME\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "$stage\Build.ps1"
 if($LASTEXITCODE){throw 'Build failed'}
 & "$PSHOME\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "$stage\Test.ps1"
 if($LASTEXITCODE){throw 'Verification failed'}
 if($TestOnly){return}
 $files=Get-ChildItem "$stage\Build" -Recurse -File | Sort-Object {$_.Name -eq 'PrismStrap.exe'}
 foreach($f in $files){
   $relative=$f.FullName.Substring(("$stage\Build\").Length)
   $dest=Join-Path "$PSScriptRoot\Build" $relative
   $old=Join-Path $backup $relative
   New-Item -ItemType Directory -Force (Split-Path -Parent $old),(Split-Path -Parent $dest) | Out-Null
   if(Test-Path -LiteralPath $dest){[IO.File]::Replace($f.FullName,$dest,$old)}
   else{[IO.File]::Move($f.FullName,$dest)}
   $installed+=@{dest=$dest;old=$old}
 }
}catch{
 foreach($pair in $installed){
   if(Test-Path -LiteralPath $pair.old){Copy-Item -LiteralPath $pair.old -Destination $pair.dest -Force}
   else{Remove-Item -LiteralPath $pair.dest}
 }
 if($TestOnly){throw}
 $_ | Out-File "$PSScriptRoot\Update-error.log"
}finally{
 if((Split-Path $stage -Parent) -eq "$PSScriptRoot\.stage" -and (Split-Path $stage -Leaf) -match '^update-[a-f0-9]{32}$' -and (Test-Path -LiteralPath $stage)){
    Remove-Item -LiteralPath $stage -Recurse -Force
 }
}
Start-Process -FilePath "$PSScriptRoot\Build\PrismStrap.exe" -ArgumentList '--updated' -WindowStyle Hidden
