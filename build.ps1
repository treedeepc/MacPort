$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$common=@('/nologo','/optimize+','/resource:Main.xaml','/resource:Languages.txt','Settings.cs','/win32icon:MacPort.ico','/resource:MacPort.ico','/r:System.Management.dll','/r:System.Xaml.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",'/r:winfsp-msil.dll','/r:System.Security.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','AssemblyInfo.cs','Engine.cs','App.cs','Tray.cs','Options.cs','Bridge.cs','Drive.cs','DiskPipe.cs','LegacyLayout.cs')
foreach($arch in 'x86','x64'){
 $target="MacPort-0.6.0\$arch"
 New-Item -ItemType Directory -Path $target -Force | Out-Null
 $dll=if($arch -eq 'x86'){'build\x86\7z.dll'}else{'7z.dll'}
 Copy-Item -LiteralPath $dll,'winfsp-msil.dll' -Destination $target -Force
 & "$fx\csc.exe" /target:winexe "/platform:$arch" "/out:$target\MacPort.exe" @common
 if($LASTEXITCODE){throw "Build failed $arch"}
}
