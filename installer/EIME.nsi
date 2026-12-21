Unicode true
Target amd64-unicode
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!define PRODUCT "EIME"
!ifndef EIME_PUBLISHER
  !define EIME_PUBLISHER "Enoogo"
!endif
!define KEY "Software\Enoogo\EIME"
!define ARP "Software\Microsoft\Windows\CurrentVersion\Uninstall\Enoogo.EIME"
!define TIP "0804:{A218723A-736B-5B8A-8092-596A43CC2DDE}{0555284F-9D6B-539A-B851-720B8550AEC7}"
!define ROOT "$INSTDIR"
!define BIN "${ROOT}\v${VERSION}"
Name "EIME · Enoogo IME"
OutFile "..\dist\EIME-${VERSION}-Windows-x64-Setup.exe"
InstallDir "$PROGRAMFILES64\EIME"
InstallDirRegKey HKLM "${ARP}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 32
ShowInstDetails show
ShowUninstDetails show
BrandingText "Enoogo IME   ·   ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "EIME"
VIAddVersionKey "CompanyName" "${EIME_PUBLISHER}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "EIME 中文输入法安装程序"
VIAddVersionKey "LegalCopyright" "Enoogo and contributors"
!define MUI_ICON "..\native\resource\eime.ico"
!define MUI_UNICON "..\native\resource\eime.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "安装 EIME 中文输入法"
!define MUI_WELCOMEPAGE_TEXT "朙月拼音、个人词库和本机统计。安装后按 Win + 空格即可选择 EIME。$\r$\n$\r$\n升级前自动备份并核验当前账户的数据，无需先卸载。可以选择程序安装位置。程序将注册 32 位和 64 位输入组件，并在登录时启动输入服务。已有的小狼毫配置保持独立。$\r$\n$\r$\n默认统计字数、编码增长次数和时间，不保存逐键原文。可以在输入偏好中关闭。"
!define MUI_WELCOMEPAGE_TITLE_3LINES
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "..\LICENSE"
!define MUI_DIRECTORYPAGE_TEXT_TOP "选择 EIME 专用程序目录。支持本机固定磁盘上的新目录、空文件夹或原 EIME 安装位置。词库、学习记录和统计留在当前 Windows 账户。"
!define MUI_DIRECTORYPAGE_TEXT_DESTINATION "程序安装位置"
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE VerifyLocation
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "EIME 已安装"
!define MUI_FINISHPAGE_TEXT "按 Win + 空格，在中文（简体，中国）下选择 EIME。输入 nihao 并按空格试试。$\r$\n$\r$\n输入 ii 查看统计，按 F4 切换方案。首次安装或升级后，部分已打开的程序可能需要重新打开。"
!define MUI_FINISHPAGE_RUN "${BIN}\EIME.exe"
!define MUI_FINISHPAGE_RUN_TEXT "打开 EIME 设置"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Var Machine
Var PriorRoot
Var PriorVersion
Function VerifyLocation
  ; Keep a not-yet-created target intact. Location.cs validates the entire
  ; normalized absolute path and checks every existing ancestor for links.
  StrCpy $0 "$INSTDIR" 1 -1
  ${If} $0 == "\"
    StrCpy $INSTDIR "$INSTDIR" -1
  ${EndIf}
  StrCpy $9 25
  ClearErrors
  ExecWait '"$PLUGINSDIR\EimeLocation.exe" check "$INSTDIR"' $9
  ${If} ${Errors}
  ${OrIf} $9 != 0
    ${If} $9 == 23
      MessageBox MB_ICONEXCLAMATION "请选择新目录、空文件夹或原 EIME 目录，以免覆盖其他文件。" /SD IDOK
    ${ElseIf} $9 == 22
      MessageBox MB_ICONEXCLAMATION "请选择使用 NTFS 或 ReFS 的本机固定磁盘。" /SD IDOK
    ${Else}
      MessageBox MB_ICONEXCLAMATION "无法使用该路径。请避免系统目录、链接、盘符根目录、百分号和超过 170 个字符的路径。错误码 $9。" /SD IDOK
    ${EndIf}
    SetErrorLevel $9
    Abort
  ${EndIf}
  SetErrorLevel 0
FunctionEnd

Function .onInit
  ${IfNot} ${IsNativeAMD64}
    MessageBox MB_ICONSTOP "EIME 需要 64 位 Windows 10 或 11。"
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegStr $PriorRoot HKLM "${ARP}" "InstallLocation"
  ReadRegStr $PriorVersion HKLM "${ARP}" "DisplayVersion"
  InitPluginsDir
  File /oname=$PLUGINSDIR\EimeLocation.exe "..\out\EimeLocation.exe"
  StrCpy $Machine 0
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} "$R0" "/MACHINE" $R1
  ${IfNot} ${Errors}
    UserInfo::GetAccountType
    Pop $R2
    ${If} $R2 != "Admin"
      SetErrorLevel 10
      Quit
    ${EndIf}
    StrCpy $Machine 1
    SetSilent silent
  ${EndIf}
FunctionEnd

Section "EIME"
  ; /D= is also honored in silent mode. Never rely on the page callback alone.
  Call VerifyLocation
  ${If} $Machine == 0
    ; A verified snapshot must exist before touching the registered version.
    ; The user process alone owns the profile, never the elevated installer.
    SetOutPath "$PLUGINSDIR"
    File /oname=PrepareUpgrade.exe "..\out\payload\EIME.exe"
    File "..\out\payload\EimeDeploy.exe"
    File "..\out\payload\rime.dll"
    DetailPrint "正在检查现有数据，并在本机创建升级前的完整备份…"
    ClearErrors
    ExecWait '"$PLUGINSDIR\PrepareUpgrade.exe" /prepare-upgrade' $1
    ${If} ${Errors}
    ${OrIf} $1 != 0
      MessageBox MB_ICONSTOP "升级前备份未通过校验，安装已停止。请关闭设置窗口，检查用户目录、磁盘空间和文件占用后重试。" /SD IDOK
      SetErrorLevel 27
      Abort
    ${EndIf}
    DetailPrint "正在注册 EIME。请允许 Windows 的管理员授权请求。"
    ClearErrors
    ExecShellWait "runas" "$EXEPATH" "/S /MACHINE /D=$INSTDIR" SW_SHOWNORMAL
    ${If} ${Errors}
      SetErrorLevel 11
      Abort
    ${EndIf}
    ; Check the actual registration in both views. A ShellExecute result isn't
    ; a reliable indication of what the elevated phase installed.
    SetRegView 32
    ReadRegStr $5 HKLM "SOFTWARE\Classes\CLSID\{A218723A-736B-5B8A-8092-596A43CC2DDE}\InprocServer32" ""
    SetRegView 64
    ReadRegStr $6 HKLM "SOFTWARE\Classes\CLSID\{A218723A-736B-5B8A-8092-596A43CC2DDE}\InprocServer32" ""
    ReadRegStr $7 HKLM "${ARP}" "DisplayVersion"
    ${If} $5 != "${BIN}\Eimex86.dll"
    ${OrIf} $6 != "${BIN}\Eimex64.dll"
    ${OrIf} $7 != "${VERSION}"
      MessageBox MB_ICONSTOP "未能完成系统注册。请检查管理员授权及输入组件后重试。" /SD IDOK
      SetErrorLevel 11
      Abort
    ${EndIf}
    DetailPrint "正在为当前用户编译拼音方案与词库…"
    SetOutPath "${BIN}"
    ExecWait '"${BIN}\EimeServer.exe" /q'
    Sleep 300
    ClearErrors
    ExecWait '"${BIN}\EIME.exe" /migrate-profile' $1
    ${If} ${Errors}
    ${OrIf} $1 != 0
      MessageBox MB_ICONSTOP "EIME 部署或用户数据核验失败。请保留 %LOCALAPPDATA%\EIME-Recovery 内的升级前备份，检查磁盘和用户目录权限。" /SD IDOK
      SetErrorLevel 12
      Abort
    ${EndIf}
    System::Call 'input::InstallLayoutOrTip(w "${TIP}", i 0) i.r2'
    ${If} $2 == 0
      MessageBox MB_ICONEXCLAMATION "系统暂未添加 EIME。请在语言设置的中文（简体，中国）键盘列表中选择 EIME。" /SD IDOK
    ${EndIf}
    ; A still-loaded TSF client may have relaunched an older service during deployment.
    Exec '"${BIN}\EimeServer.exe" /restart'
    ReadRegDWORD $8 HKLM "${ARP}" "CleanupPending"
    ${If} $8 == 1
      DetailPrint "旧输入组件仍被占用。下次重启 Windows 时会自动清理。"
      MessageBox MB_ICONINFORMATION "EIME 已更新。部分应用还在使用旧输入组件，请在方便时重启 Windows 完成清理。不会自动重启。" /SD IDOK
    ${EndIf}
    DetailPrint "EIME 已就绪。"
  ${Else}
    SetShellVarContext all
    SetRegView 64
    StrCpy $9 25
    ClearErrors
    ExecWait '"$PLUGINSDIR\EimeLocation.exe" prepare "$INSTDIR"' $9
    ${If} ${Errors}
    ${OrIf} $9 != 0
      SetErrorLevel 25
      Quit
    ${EndIf}
    SetOverwrite ifdiff
    SetOutPath "${BIN}"
    File /r "..\out\payload\*"
    ClearErrors
    ExecWait '"$WINDIR\SysWOW64\regsvr32.exe" /s "${BIN}\Eimex86.dll"' $4
    ${If} ${Errors}
    ${OrIf} $4 != 0
      SetErrorLevel 14
      Quit
    ${EndIf}
    ClearErrors
    ExecWait '"$SYSDIR\regsvr32.exe" /s "${BIN}\Eimex64.dll"' $4
    ${If} ${Errors}
    ${OrIf} $4 != 0
      ExecWait '"$WINDIR\SysWOW64\regsvr32.exe" /s /u "${BIN}\Eimex86.dll"'
      SetErrorLevel 15
      Quit
    ${EndIf}
    SetRegView 32
    WriteRegStr HKLM "${KEY}" "EimeRoot" "${BIN}"
    SetRegView 64
    WriteRegStr HKLM "${KEY}" "EimeRoot" "${BIN}"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "Enoogo.EIME" '"${BIN}\EimeServer.exe"'
    WriteUninstaller "${ROOT}\Uninstall.exe"
    WriteRegStr HKLM "${ARP}" "DisplayName" "EIME 中文输入法"
    WriteRegStr HKLM "${ARP}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKLM "${ARP}" "Publisher" "${EIME_PUBLISHER}"
    WriteRegStr HKLM "${ARP}" "DisplayIcon" "${BIN}\EIME.exe"
    WriteRegStr HKLM "${ARP}" "InstallLocation" "${ROOT}"
    WriteRegStr HKLM "${ARP}" "UninstallString" '"${ROOT}\Uninstall.exe"'
    WriteRegStr HKLM "${ARP}" "URLInfoAbout" "https://github.com/Enoogo/EIME"
    WriteRegDWORD HKLM "${ARP}" "NoModify" 1
    WriteRegDWORD HKLM "${ARP}" "NoRepair" 1
    CreateDirectory "$SMPROGRAMS\EIME"
    CreateShortCut "$SMPROGRAMS\EIME\EIME 设置.lnk" "${BIN}\EIME.exe"
    CreateShortCut "$SMPROGRAMS\EIME\我的词库.lnk" "${BIN}\EIME.exe" "/dict"
    CreateShortCut "$SMPROGRAMS\EIME\输入统计.lnk" "${BIN}\EIME.exe" "/stats"
    CreateShortCut "$SMPROGRAMS\EIME\重新部署.lnk" "${BIN}\EimeDeploy.exe" "/deploy"
    CreateShortCut "$SMPROGRAMS\EIME\启动输入服务.lnk" "${BIN}\EimeServer.exe"
    CreateShortCut "$SMPROGRAMS\EIME\存储空间.lnk" "${BIN}\EIME.exe" "/storage"
    ; Location.cs validated the existing installation tree and rejected links.
    ; Remove only allowlisted old program files under this registered root.
    ${If} $PriorRoot == $INSTDIR
      ExecWait '"${BIN}\EimeServer.exe" /q'
      Sleep 350
      !include "..\out\previous.nsh"
    ${EndIf}
    WriteRegDWORD HKLM "${ARP}" "CleanupPending" 0
    IfRebootFlag 0 +2
    WriteRegDWORD HKLM "${ARP}" "CleanupPending" 1
    ; Never recursively remove another location. Disable the outdated uninstaller
    ; only when its root and version match the previously registered EIME.
    ${If} $PriorRoot != ""
    ${AndIf} $PriorRoot != $INSTDIR
      IfFileExists "$PriorRoot\v$PriorVersion\EimeServer.exe" 0 +2
      Delete /REBOOTOK "$PriorRoot\Uninstall.exe"
    ${EndIf}
    SetErrorLevel 0
  ${EndIf}
SectionEnd

Function un.onInit
  SetRegView 64
  ReadRegStr $1 HKLM "${ARP}" "InstallLocation"
  ReadRegStr $2 HKLM "${ARP}" "DisplayVersion"
  ${If} $1 == ""
  ${OrIf} $2 != "${VERSION}"
    SetErrorLevel 26
    Abort
  ${EndIf}
  StrCpy $INSTDIR "$1"
  UserInfo::GetAccountType
  Pop $0
  ${If} $0 != "Admin"
    ExecShellWait "runas" "${ROOT}\Uninstall.exe" "" SW_SHOWNORMAL
    Quit
  ${EndIf}
FunctionEnd

Section "Uninstall"
  SetShellVarContext all
  ExecWait '"${BIN}\EimeServer.exe" /q'
  Sleep 300
  System::Call 'input::InstallLayoutOrTip(w "${TIP}", i 1) i.r0'
  ExecWait '"$WINDIR\SysWOW64\regsvr32.exe" /s /u "${BIN}\Eimex86.dll"'
  ExecWait '"$SYSDIR\regsvr32.exe" /s /u "${BIN}\Eimex64.dll"'
  SetRegView 32
  DeleteRegKey HKLM "${KEY}"
  SetRegView 64
  DeleteRegKey HKLM "${KEY}"
  DeleteRegValue HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "Enoogo.EIME"
  DeleteRegKey HKLM "${ARP}"
  Delete "$SMPROGRAMS\EIME\EIME 设置.lnk"
  Delete "$SMPROGRAMS\EIME\我的词库.lnk"
  Delete "$SMPROGRAMS\EIME\输入统计.lnk"
  Delete "$SMPROGRAMS\EIME\重新部署.lnk"
  Delete "$SMPROGRAMS\EIME\启动输入服务.lnk"
  Delete "$SMPROGRAMS\EIME\存储空间.lnk"
  RMDir "$SMPROGRAMS\EIME"
  !include "..\out\remove.nsh"
  Delete "${ROOT}\Uninstall.exe"
  RMDir "${ROOT}"
SectionEnd
