# Windows PowerShell, STA. Render the in-menu watermark off screen, without game/ETW traffic.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Web.Extensions
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root\Build\PrismStrap.dll"))
$type=$assembly.GetType("Prism")
$p=[Activator]::CreateInstance($type)
$flags=[Reflection.BindingFlags]'NonPublic,Instance,Static'
$type.GetField('config',$flags).SetValue($null,"$root\Build\unused-test-settings.json")
$type.GetField('folder',$flags).SetValue($null,"$root\Build")
$type.GetMethod('Init',$flags).Invoke($p,@())
$s=$type.GetField('s',$flags).GetValue($p)
$s.session=$true
$s.compact=$true
$s.keys=$true
$s.nick='Demo'
$type.GetField('pid',$flags).SetValue($p,123)
$preview=$type.GetField('preview',$flags).GetValue($p)
$refresh=$type.GetMethod('Refresh',$flags)
$fps=$type.GetField('fps',$flags)
$size=[Windows.Size]::new(800,155)
$rect=[Windows.Rect]::new(0,0,800,155)
foreach($n in 1..4){
 [GC]::Collect()
 $gc=[GC]::CollectionCount(0)
 $clock=[Diagnostics.Stopwatch]::StartNew()
 for($i=0;$i -lt 600;$i++){
  $fps.SetValue($p,[int](110+$i%20))
  $refresh.Invoke($p,@())
  $preview.Measure($size)
  $preview.Arrange($rect)
  $preview.UpdateLayout()
 }
 $clock.Stop()
 "600 updates: $($clock.ElapsedMilliseconds) ms, Gen0: $([GC]::CollectionCount(0)-$gc)"
}
