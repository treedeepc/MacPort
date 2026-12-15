$ErrorActionPreference='Stop'
. "$PSScriptRoot\build.ps1"
$dir='build\tests\x64'
New-Item -ItemType Directory -Path $dir -Force | Out-Null
Copy-Item -LiteralPath 'build\bin\x64\MacPortReader.exe','deps\winfsp-msil.dll','deps\x64\7z.dll' -Destination $dir -Force
& "$fx\csc.exe" /platform:x64 /main:Verify "/out:$dir\Verify.exe" @common tests\Verify.cs
if($LASTEXITCODE){throw 'Verify build failed'}
& ".\$dir\Verify.exe"
if($LASTEXITCODE){throw "Mount verification failed: $LASTEXITCODE"}