$ErrorActionPreference='Stop'
. "$PSScriptRoot\build.ps1"
$before=(Get-FileHash tests/files.hfs,tests/sample.apfs).Hash -join ','
foreach($a in 'x86','x64'){
 $t="tests\$a"
 New-Item -ItemType Directory -Path $t -Force | Out-Null
 Copy-Item tests/sample.apfs "$t/second.apfs" -Force
 Copy-Item -LiteralPath "MacPort-0.5.1\$a\7z.dll","MacPort-0.5.1\$a\winfsp-msil.dll","MacPort-0.5.1\$a\MacPortReader.exe" -Destination $t -Force
 & "$fx\csc.exe" /nologo "/platform:$a" "/out:$t\Test.exe" /main:Test @common tests\Test.cs
 if($LASTEXITCODE){throw "Build failed $a"}
 & ".\$t\Test.exe"
 if($LASTEXITCODE){throw "Engine test failed $a"}
 & "$fx\csc.exe" /define:TEST /target:winexe "/platform:$a" "/out:$t\UI.exe" @common
 if($LASTEXITCODE){throw "UI build failed $a"}
 foreach($arg in '--check','--tray-test'){
  $p=Start-Process ".\$t\UI.exe" -ArgumentList $arg -WindowStyle Hidden -PassThru
  if(!$p.WaitForExit(45000) -or $p.ExitCode){throw "$a $arg failed $($p.ExitCode)"}
  "$a $arg PASS"
 }
 Copy-Item tests/mounted.png "$t\mounted.png" -Force
 if($before -ne ((Get-FileHash tests/files.hfs,tests/sample.apfs).Hash -join ',')){throw 'Source changed'}
}
