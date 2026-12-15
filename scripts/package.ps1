$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
New-Item -ItemType Directory -Path build\installer -Force | Out-Null
foreach($name in 'ndp48.exe','winfsp.msi'){
 $sig=Get-AuthenticodeSignature -LiteralPath "deps/$name"
 if($sig.Status -ne 'Valid'){throw "Invalid signature: $name"}
}
$pin=(Get-FileHash deps/ndp48.exe).Hash
if(!(Select-String -Path installer/FetchRuntime.c -SimpleMatch ('#define EXPECTED_SHA256 "'+$pin+'"'))){throw 'Lite runtime hash differs from Full'}
foreach($name in 'FetchRuntime','CloseMacPort'){
 $flags=if($name -eq 'FetchRuntime'){'-lwinhttp','-ladvapi32'}else{'-municode','-lrstrtmgr'}
 if(Get-Command i686-w64-mingw32-gcc.exe -ErrorAction SilentlyContinue){
  & i686-w64-mingw32-gcc.exe -Os -s -mwindows "installer/$name.c" -o "build/installer/$name.exe" @flags
 }else{
  wsl -d Debian --exec /var/tmp/macport-tools32/usr/bin/i686-w64-mingw32-gcc-posix -Os -s -mwindows "installer/$name.c" -o "build/installer/$name.exe" @flags
 }
 if($LASTEXITCODE){throw "Installer helper build failed: $name"}
}
.\scripts\build.ps1
$zip="C:\Program Files\7-Zip\7z.exe"
New-Item -ItemType Directory -Path dist -Force | Out-Null
$hashes=foreach($arch in 'x64','x86'){
 foreach($edition in 'Lite','Full'){
  $file="MacPort-0.6.3-$arch-$edition.exe"
  $path="dist/$file"
  $flags=@("-DARCH=$arch")
  if($edition -eq 'Full'){$flags+='-DFULL'}
  if(Get-Command makensis.exe -ErrorAction SilentlyContinue){
   $winFlags=$flags | ForEach-Object {$_.Replace('-D','/D')}
   & makensis.exe /V2 /INPUTCHARSET UTF8 @winFlags installer/setup.nsi | Out-Host
  }else{
   wsl -d Debian --exec env NSISDIR=/var/tmp/macport-nsis/usr/share/nsis /var/tmp/macport-nsis/usr/bin/makensis -V2 -INPUTCHARSET UTF8 @flags installer/setup.nsi | Out-Host
  }
  if($LASTEXITCODE){throw "NSIS failed $file"}
  $verify="build/verify-"+[guid]::NewGuid().ToString('N')
  & $zip x $path "-o$verify" -y -bso0
  if($LASTEXITCODE){throw "Extraction failed $file"}
  $sources=Get-ChildItem -LiteralPath $verify -File -Recurse | Where-Object Extension -in '.zip','.7z','.tar','.gz','.cs','.c','.cpp','.h','.hpp','.sh','.ps1','.py','.rc','.nsi','.nsh','.xaml'
  if($sources){throw "Unexpected source or archive in $file : $($sources.Name)"}
  foreach($notice in @(@("LICENSE","LICENSE.txt"),@("docs/licenses/LGPL-2.1.txt","LGPL-2.1.txt"),@("docs/EULA.txt","EULA.txt"),@("deps/WinFsp-License.txt","WinFsp-License.txt"),@("deps/7-Zip-License.txt","7-Zip-License.txt"),@("third_party/apfs-fuse/LICENSE","APFS-License.txt"))){
   if((Get-FileHash $notice[0]).Hash -ne (Get-FileHash (Join-Path $verify $notice[1])).Hash){throw "License mismatch in $file : $($notice[1])"}
  }
  $ndp=Join-Path $verify '$PLUGINSDIR\ndp48.exe'
  foreach($helper in 'CloseMacPort.exe','FetchRuntime.exe'){
   $extracted=Join-Path $verify ('$PLUGINSDIR\'+$helper)
   $expected=$helper -eq 'CloseMacPort.exe' -or $edition -eq 'Lite'
   if((Test-Path -LiteralPath $extracted) -ne $expected){throw "Unexpected helper $helper in $file"}
   if($expected -and (Get-FileHash -LiteralPath $extracted).Hash -ne (Get-FileHash "build/installer/$helper").Hash){throw "Wrong helper $helper in $file"}
  }
  if((Test-Path -LiteralPath $ndp) -ne ($edition -eq 'Full')){throw "Unexpected .NET payload $file"}
  if($edition -eq 'Full' -and (Get-FileHash -LiteralPath $ndp).Hash -ne (Get-FileHash deps/ndp48.exe).Hash){throw "Wrong runtime $file"}
  foreach($name in 'MacPort.exe','MacPortReader.exe','7z.dll','winfsp-msil.dll'){
   if((Get-FileHash "$verify/$name").Hash -ne (Get-FileHash "build/bin/$arch/$name").Hash){throw "Wrong payload $file $name"}
  }
  if((Get-FileHash -LiteralPath (Join-Path $verify '$PLUGINSDIR\winfsp.msi')).Hash -ne (Get-FileHash deps/winfsp.msi).Hash){throw "Wrong driver $file"}
  $checked=(Resolve-Path $verify).Path
  if($checked -match '\\build\\verify-[a-f0-9]{32}$' -and (Split-Path $checked) -eq (Resolve-Path build).Path){Remove-Item -LiteralPath $checked -Recurse -Force}
  Write-Host "$file verified $((Get-Item $path).Length)"
  (Get-FileHash $path).Hash+"  "+$file
 }
}
Set-Content dist/SHA256SUMS.txt $hashes -Encoding ascii
