$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$common=@('/nologo','/optimize+','/resource:src\MacPort\Main.xaml,Main.xaml','/resource:src\MacPort\Languages.txt,Languages.txt','src\MacPort\Settings.cs','/win32icon:assets\MacPort.ico','/resource:assets\MacPort.ico,MacPort.ico','/r:System.Management.dll','/r:System.Xaml.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",'/r:deps\winfsp-msil.dll','/r:System.Security.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','src\MacPort\AssemblyInfo.cs','src\MacPort\Engine.cs','src\MacPort\App.cs','src\MacPort\Tray.cs','src\MacPort\Options.cs','src\MacPort\Bridge.cs','src\MacPort\Drive.cs','src\MacPort\DiskPipe.cs','src\MacPort\LegacyLayout.cs')
foreach($arch in 'x86','x64'){
 $target="build\bin\$arch"
 New-Item -ItemType Directory -Path $target -Force | Out-Null
 $dll=if($arch -eq 'x86'){'deps\x86\7z.dll'}else{'deps\x64\7z.dll'}
 Copy-Item -LiteralPath $dll,'deps\winfsp-msil.dll' -Destination $target -Force
 & "$fx\csc.exe" /target:winexe "/platform:$arch" "/out:$target\MacPort.exe" @common
 if($LASTEXITCODE){throw "Build failed $arch"}
}
