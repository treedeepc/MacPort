Unicode true
!cd ".."
!include MUI2.nsh
!include x64.nsh
!include LogicLib.nsh
!include WinVer.nsh
!ifndef ARCH
 !error "Set ARCH=x86 or ARCH=x64"
!endif
!if "${ARCH}" == "x64"
 !define BITS "64"
!else if "${ARCH}" == "x86"
 !define BITS "32"
!else
 !error "Unsupported architecture"
!endif
!ifdef FULL
 !define FLAVOR "Full"
 !define TITLE "完整离线版"
 !define DEPS "包含 WinFsp 和 .NET Framework 4.8。"
!else
 !define FLAVOR "Lite"
 !define TITLE "轻量版"
 !define DEPS "包含 WinFsp。缺少 .NET Framework 4.8 时将从微软自动下载并安装（约 116 MB）。"
!endif
Name "MacPort 0.6.5"
OutFile "dist/MacPort-0.6.5-${ARCH}-${FLAVOR}.exe"
InstallDir "$PROGRAMFILES\MacPort"
RequestExecutionLevel admin
SetCompressor zlib
VIProductVersion "0.6.5.0"
VIAddVersionKey "CompanyName" "TreeDeep"
VIAddVersionKey "ProductVersion" "0.6.5"
VIAddVersionKey "ProductName" "MacPort"
VIAddVersionKey "FileDescription" "MacPort Windows ${ARCH} ${TITLE}"
VIAddVersionKey "FileVersion" "0.6.5"
VIAddVersionKey "LegalCopyright" "MacPort"
!define MUI_ICON "assets/MacPort.ico"
!define MUI_UNICON "assets/MacPort.ico"
!define MUI_WELCOMEPAGE_TITLE "欢迎安装 MacPort"
!define MUI_WELCOMEPAGE_TEXT "在 Windows 中只读挂载 APFS 磁盘，浏览 HFS+ 文件。$\r$\n$\r$\n${BITS} 位${TITLE}。${DEPS}Windows 7 请先安装 SP1、SHA-2 支持和根证书更新。$\r$\n$\r$\n安装时会自动卸载 MacPort 挂载的盘符并退出程序。请先完成复制并关闭盘符中的文件。"
!insertmacro MUI_PAGE_WELCOME
!define MUI_PAGE_HEADER_TEXT "软件许可协议（GNU GPLv3）"
!define MUI_PAGE_HEADER_SUBTEXT "MacPort 自有代码采用 GNU GPL 第 3 版。"
!define MUI_LICENSEPAGE_TEXT_TOP "以下为中文说明，后附英文许可原文。"
!define MUI_LICENSEPAGE_TEXT_BOTTOM "点击「下一步」查看隐私政策。"
!define MUI_LICENSEPAGE_BUTTON "下一步(&N) >"
!insertmacro MUI_PAGE_LICENSE "docs/EULA.txt"
!define MUI_PAGE_HEADER_TEXT "隐私政策"
!define MUI_PAGE_HEADER_SUBTEXT "了解 MacPort 如何读取磁盘和保存本机设置。"
!define MUI_LICENSEPAGE_TEXT_TOP "请阅读以下隐私政策。"
!define MUI_LICENSEPAGE_TEXT_BOTTOM "点击「安装」开始安装。记住密码和自动挂载默认关闭。"
!define MUI_LICENSEPAGE_BUTTON "安装(&I)"
!insertmacro MUI_PAGE_LICENSE "docs/Privacy.txt"
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TEXT "MacPort 已安装完成。点击「完成」退出安装向导。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\MacPort.exe"
!define MUI_FINISHPAGE_RUN_TEXT "启动 MacPort"
!define MUI_FINISHPAGE_RUN_FUNCTION LaunchMacPort
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MacPort"
; Ask the desktop shell to launch in the interactive session, not the elevated installer.
Function LaunchMacPort
 ClearErrors
 Exec '"$WINDIR\explorer.exe" "$INSTDIR\MacPort.exe"'
 IfErrors 0 +2
 MessageBox MB_ICONEXCLAMATION "无法自动启动，请从开始菜单打开 MacPort。"
FunctionEnd
Function .onInit
!if "${ARCH}" == "x64"
 ${IfNot} ${RunningX64}
  MessageBox MB_ICONSTOP "请使用 MacPort x86 安装包。" /SD IDOK
  SetErrorLevel 1
  Abort
 ${EndIf}
!else
 ${If} ${RunningX64}
  MessageBox MB_ICONSTOP "检测到 64 位 Windows，请使用 MacPort x64 安装包。" /SD IDOK
  SetErrorLevel 1
  Abort
 ${EndIf}
!endif
 ${IfNot} ${AtLeastWin7}
  MessageBox MB_ICONSTOP "MacPort 最低需要 Windows 7 SP1。"
  Abort
 ${EndIf}
 ${If} ${IsWin7}
 ${AndIfNot} ${AtLeastServicePack} 1
  MessageBox MB_ICONSTOP "请先安装 Windows 7 SP1 和 SHA-2 系统更新。"
  Abort
 ${EndIf}
 ${If} ${IsWin8}
  MessageBox MB_ICONSTOP "Windows 8.0 不支持 .NET Framework 4.8，请升级至 Windows 8.1 或更新版本。"
  Abort
 ${EndIf}
 ${If} ${RunningX64}
  StrCpy $INSTDIR "$PROGRAMFILES64\MacPort"
 ${Else}
  StrCpy $INSTDIR "$PROGRAMFILES\MacPort"
 ${EndIf}
 SetShellVarContext all
FunctionEnd
!macro CheckResult name
 ${If} $0 == 3010
  SetRebootFlag true
 ${ElseIf} $0 != 0
  MessageBox MB_ICONSTOP "${name} 安装失败，返回码 $0。请重启后重试。" /SD IDOK
  SetErrorLevel 1
  Abort
 ${EndIf}
!macroend
!include "installer/Runtime.nsh"
Section "MacPort"
 InitPluginsDir
 ${If} ${RunningX64}
  SetRegView 64
 ${Else}
  SetRegView 32
 ${EndIf}
 ReadRegDWORD $1 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
 !insertmacro InstallDependencies
 SetRegView 32
 ReadRegStr $1 HKLM "SOFTWARE\WinFsp" "InstallDir"
 StrCpy $2 0
 ${If} $1 != ""
  ${If} ${RunningX64}
   GetDLLVersion "$1\bin\winfsp-x64.dll" $2 $3
  ${Else}
   GetDLLVersion "$1\bin\winfsp-x86.dll" $2 $3
  ${EndIf}
 ${EndIf}
 ${If} $2 < 131074
  DetailPrint "正在安装 WinFsp 文件系统驱动"
  File "/oname=$PLUGINSDIR\winfsp.msi" "deps/winfsp.msi"
  StrCpy $0 -1
  ExecWait '"$SYSDIR\msiexec.exe" /i "$PLUGINSDIR\winfsp.msi" /qn /norestart' $0
  !insertmacro CheckResult "WinFsp"
 ${EndIf}
 ${If} ${RunningX64}
  SetRegView 64
 ${Else}
  SetRegView 32
 ${EndIf}
 SetCompress auto
 SetOutPath "$INSTDIR"
 File "build/bin/${ARCH}/MacPort.exe"
 File "build/bin/${ARCH}/MacPortReader.exe"
 File "build/bin/${ARCH}/7z.dll"
 File "deps/winfsp-msil.dll"
 File "assets/MacPort.ico"
 File "docs/licenses/LGPL-2.1.txt"
 File "deps/7-Zip-License.txt"
 File "deps/WinFsp-License.txt"
 File "/oname=APFS-License.txt" "third_party/apfs-fuse/LICENSE"
 File "docs/使用说明.txt"
 File "/oname=LICENSE.txt" "LICENSE"
 File "docs/EULA.txt"
 File "docs/Privacy.txt"
 ; Remove the source archive installed by earlier MacPort versions.
 Delete "$INSTDIR\ReaderSource.zip"
 WriteUninstaller "$INSTDIR\Uninstall.exe"
 CreateShortcut "$DESKTOP\MacPort.lnk" "$INSTDIR\MacPort.exe"
 CreateShortcut "$SMPROGRAMS\MacPort.lnk" "$INSTDIR\MacPort.exe"
 WriteRegStr HKLM "${UNKEY}" "DisplayName" "MacPort"
 WriteRegStr HKLM "${UNKEY}" "Publisher" "TreeDeep"
 WriteRegStr HKLM "${UNKEY}" "DisplayVersion" "0.6.5"
 WriteRegStr HKLM "${UNKEY}" "DisplayIcon" "$INSTDIR\MacPort.exe"
 WriteRegStr HKLM "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
 WriteRegDWORD HKLM "${UNKEY}" "NoModify" 1
 WriteRegDWORD HKLM "${UNKEY}" "NoRepair" 1
SectionEnd
Section "Uninstall"
 ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "MacPort"
 ${If} $0 == '"$INSTDIR\MacPort.exe" --tray'
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "MacPort"
 ${EndIf}
 SetShellVarContext all
 ${If} ${RunningX64}
  SetRegView 64
 ${Else}
  SetRegView 32
 ${EndIf}
 Delete "$DESKTOP\MacPort.lnk"
 Delete "$SMPROGRAMS\MacPort.lnk"
 Delete "$INSTDIR\MacPort.exe"
 Delete "$INSTDIR\MacPortReader.exe"
 Delete "$INSTDIR\7z.dll"
 Delete "$INSTDIR\winfsp-msil.dll"
 Delete "$INSTDIR\MacPort.ico"
 Delete "$INSTDIR\LGPL-2.1.txt"
 Delete "$INSTDIR\7-Zip-License.txt"
 Delete "$INSTDIR\WinFsp-License.txt"
 Delete "$INSTDIR\APFS-License.txt"
 Delete "$INSTDIR\使用说明.txt"
 Delete "$INSTDIR\LICENSE.txt"
 Delete "$INSTDIR\EULA.txt"
 Delete "$INSTDIR\Privacy.txt"
 Delete "$INSTDIR\ReaderSource.zip"
 Delete "$INSTDIR\Uninstall.exe"
 RMDir "$INSTDIR"
 DeleteRegKey HKLM "${UNKEY}"
SectionEnd
