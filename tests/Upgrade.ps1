$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
foreach($arch in 'x86','x64'){
 $dir=(Resolve-Path "build\tests\$arch").Path
 Copy-Item "$dir\UI.exe" "$dir\MacPort.exe" -Force
 foreach($mode in '--upgrade-test','--legacy-test'){
  $ready="$dir\ready.txt"
  if(Test-Path $ready){Remove-Item -LiteralPath $ready}
  $p=Start-Process "$dir\MacPort.exe" -ArgumentList $mode -WindowStyle Hidden -PassThru
  try{
   for($i=0;$i -lt 200 -and !(Test-Path $ready) -and !$p.HasExited;$i++){Start-Sleep -Milliseconds 100}
   $points=@(Get-Content $ready | ForEach-Object {$_+'\'})
   if($points.Count -ne 2 -or ($points | Where-Object {!(Test-Path $_)})){throw "Mount missing"}
   $s=Start-Process build\installer\CloseMacPort.exe -ArgumentList ('"'+$dir+'"') -WindowStyle Hidden -PassThru -Wait
   if($s.ExitCode -or !$p.WaitForExit(5000) -or $p.ExitCode -or ($points | Where-Object {Test-Path $_})){throw "$arch $mode exit failed $($s.ExitCode)"}
   "$arch $mode PASS"
  }finally{
   if(!$p.HasExited){$p.Kill();$p.WaitForExit()}
  }
 }
}
