!macro InstallDependencies
 SetOutPath "$PLUGINSDIR"
 SetCompress off
 ${If} $1 < 528040
!ifdef FULL
  File "/oname=$PLUGINSDIR\ndp48.exe" "deps/ndp48.exe"
!else
  File "build/installer/FetchRuntime.exe"
  download:
  DetailPrint "正在从微软下载并校验 .NET Framework 4.8（约 116 MB）…"
  StrCpy $0 -1
  ExecWait '"$PLUGINSDIR\FetchRuntime.exe"' $0
  ${If} $0 != 0
   StrCpy $2 "下载失败，请检查网络连接和系统证书。"
   ${If} $0 == 2
    StrCpy $2 "文件不完整或 SHA-256 校验失败，未执行该文件。"
   ${ElseIf} $0 == 3
    StrCpy $2 "无法保存或校验安装文件，请检查临时目录和剩余空间。"
   ${EndIf}
   MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION ".NET Framework 4.8 $2$\r$\n可重试，或取消后使用 MacPort ${ARCH} 完整离线版。" /SD IDCANCEL IDRETRY download
   SetErrorLevel 1
   Abort
  ${EndIf}
!endif
  DetailPrint "正在安装 Microsoft .NET Framework 4.8"
  StrCpy $0 -1
  ExecWait '"$PLUGINSDIR\ndp48.exe" /q /norestart' $0
  !insertmacro CheckResult ".NET Framework"
 ${EndIf}
 File "build/installer/CloseMacPort.exe"
 closeApp:
 DetailPrint "正在卸载 MacPort 挂载的盘符并退出程序…"
 StrCpy $0 -1
 ExecWait '"$PLUGINSDIR\CloseMacPort.exe" "$INSTDIR"' $0
 ${If} $0 != 0
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "MacPort 尚未退出或盘符仍在使用。请完成复制、关闭打开的文件后重试。若旧版本无法自动退出，请从托盘卸载盘符并退出。" /SD IDCANCEL IDRETRY closeApp
  SetErrorLevel 1
  Abort
 ${EndIf}
!macroend
