; SigxorTranslate NSIS 安装脚本（由 scripts/build-installer.ps1 调用）
; 每用户安装到 %LOCALAPPDATA%\Programs\SigxorTranslate，无需管理员权限。
; 卸载时保留 文档\FNSoftware\SigxorTranslate 中的用户数据（设置、WebView2 缓存）。
;
; 编译宏（均由脚本通过 /D 传入）：
;   APP_VERSION   版本号，如 0.1.0
;   SRCDIR        发布目录（含 SigxorTranslate.exe 与 NOTICE）
;   OUTFILE       输出安装包路径
;   ICONFILE      安装包图标（.ico）
;   LICENSEFILE   许可协议文本

Unicode true

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"

!ifndef APP_ID
  !define APP_ID "SigxorTranslate"
!endif
!ifndef APP_VERSION
  !define APP_VERSION "0.0.0"
!endif
!ifndef OUTFILE
  !define OUTFILE "SigxorTranslate-${APP_VERSION}-win-x64-setup.exe"
!endif
!ifndef ICONFILE
  !define ICONFILE "..\SigxorTranslate\Resources\icon.ico"
!endif
!ifndef LICENSEFILE
  !define LICENSEFILE "..\LICENSE"
!endif
!ifndef SRCDIR
  !error "SRCDIR must be defined (directory containing ${APP_ID}.exe and NOTICE)"
!endif

!define PRODUCT_NAME "燧岚翻译"
; 旧版开始菜单英文搜索别名快捷方式（BRAND-05 已取消，仅用于安装 / 卸载清理）
!define LEGACY_SEARCH_ALIAS "Sigxor Translate"
!define PRODUCT_PUBLISHER "燧岚"
!define PRODUCT_URL "https://github.com/pengcunfu/sigxortranslate"
!define APP_KEY "Software\${APP_ID}"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APP_ID}"
; 改名前的旧标识（SigXorTranslate），用于安装 / 卸载时清理旧入口（BRAND-08）
!define LEGACY_APP_ID "SigXorTranslate"
!define LEGACY_SIGXOR_SEARCH_ALIAS "SigXor Translate"
!define LEGACY_APP_KEY "Software\${LEGACY_APP_ID}"
!define LEGACY_UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${LEGACY_APP_ID}"
!define LEGACY_INSTALL_DIR "$LOCALAPPDATA\Programs\${LEGACY_APP_ID}"

Name "${PRODUCT_NAME}"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\${APP_ID}"
InstallDirRegKey HKCU "${APP_KEY}" "InstallDir"
RequestExecutionLevel user
ShowInstDetails show
ShowUninstDetails show
BrandingText "${PRODUCT_NAME} ${APP_VERSION}"

VIProductVersion "${APP_VERSION}.0"
VIFileVersion "${APP_VERSION}.0"
VIAddVersionKey "ProductName" "${PRODUCT_NAME}"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "FileVersion" "${APP_VERSION}"
VIAddVersionKey "FileDescription" "${PRODUCT_NAME} 安装程序"
VIAddVersionKey "CompanyName" "${PRODUCT_PUBLISHER}"
VIAddVersionKey "LegalCopyright" "© 2026 pengcunfu"
VIAddVersionKey "OriginalFilename" "${APP_ID}-${APP_VERSION}-win-x64-setup.exe"

!define MUI_ICON "${ICONFILE}"
!define MUI_UNICON "${ICONFILE}"
!define MUI_ABORTWARNING

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${LICENSEFILE}"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_ID}.exe"
!define MUI_FINISHPAGE_RUN_TEXT "运行 ${PRODUCT_NAME}"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"
!insertmacro MUI_LANGUAGE "English"

LangString DESC_MAIN ${LANG_SIMPCHINESE} "安装 ${PRODUCT_NAME} 主程序与卸载程序。"
LangString DESC_MAIN ${LANG_ENGLISH} "Install ${PRODUCT_NAME} and its uninstaller."
LangString DESC_DESKTOP ${LANG_SIMPCHINESE} "在桌面创建快捷方式。"
LangString DESC_DESKTOP ${LANG_ENGLISH} "Create a desktop shortcut."
LangString MSG_NO_DOTNET ${LANG_SIMPCHINESE} "未检测到 .NET 10 Desktop Runtime（x64）。$\r$\n程序需要该运行时才能启动，可从 https://dotnet.microsoft.com/download/dotnet/10.0 下载安装。$\r$\n$\r$\n是否仍要继续安装？"
LangString MSG_NO_DOTNET ${LANG_ENGLISH} ".NET 10 Desktop Runtime (x64) was not detected.$\r$\nThe application requires it to run. Download it from https://dotnet.microsoft.com/download/dotnet/10.0$\r$\n$\r$\nContinue installation anyway?"
LangString MSG_NO_WEBVIEW2 ${LANG_SIMPCHINESE} "未检测到 Microsoft Edge WebView2 Runtime。$\r$\n网页翻译界面需要它，安装程序将继续。是否现在打开下载页面？"
LangString MSG_NO_WEBVIEW2 ${LANG_ENGLISH} "Microsoft Edge WebView2 Runtime was not detected.$\r$\nThe web translator UI requires it. Installation will continue. Open the download page now?"
LangString MSG_NOT_X64 ${LANG_SIMPCHINESE} "本程序仅支持 64 位 Windows 10 / 11。"
LangString MSG_NOT_X64 ${LANG_ENGLISH} "This application requires 64-bit Windows 10 / 11."

!macro CheckDesktopRuntimeKey KEY
  StrCpy $0 0
  ${Do}
    ClearErrors
    EnumRegValue $1 HKLM "${KEY}" $0
    ${If} ${Errors}
      ${ExitDo}
    ${EndIf}
    ${If} $1 == ""
      ${ExitDo}
    ${EndIf}
    StrCpy $2 $1 3
    ${If} $2 == "10."
      StrCpy $R0 1
      ${ExitDo}
    ${EndIf}
    IntOp $0 $0 + 1
  ${Loop}
!macroend

Function CheckRuntime
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "$(MSG_NOT_X64)"
    Abort
  ${EndIf}

  ; .NET 官方 x64 运行时把共享框架版本写在 WOW6432Node 下的 sharedfx 键里，
  ; 32 位视图与 64 位视图都查一遍，兼容不同的安装方式。
  StrCpy $R0 0
  SetRegView 32
  !insertmacro CheckDesktopRuntimeKey "SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App"
  SetRegView 64
  !insertmacro CheckDesktopRuntimeKey "SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App"
  SetRegView 32

  ${If} $R0 != 1
    MessageBox MB_YESNO|MB_ICONEXCLAMATION "$(MSG_NO_DOTNET)" /SD IDYES IDYES +2
    Abort
  ${EndIf}

  ; WebView2 Runtime：缺失时仅提示，不阻断安装。
  SetRegView 64
  ClearErrors
  ReadRegStr $2 HKLM "SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}" "pv"
  ${If} $2 == ""
    ReadRegStr $2 HKLM "SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}" "pv"
  ${EndIf}
  ${If} $2 == ""
    ReadRegStr $2 HKCU "Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}" "pv"
  ${EndIf}
  SetRegView 32
  ${If} $2 == ""
    MessageBox MB_YESNO|MB_ICONQUESTION "$(MSG_NO_WEBVIEW2)" /SD IDNO IDNO +2
    ExecShell "open" "https://go.microsoft.com/fwlink/p/?LinkId=2124703"
  ${EndIf}
FunctionEnd

Function KillApp
  nsExec::Exec 'taskkill /IM ${APP_ID}.exe /T'
  Pop $0
  Sleep 800
  nsExec::Exec 'taskkill /IM ${APP_ID}.exe /F /T'
  Pop $0
  nsExec::Exec 'taskkill /IM ${LEGACY_APP_ID}.exe /F /T'
  Pop $0
  Sleep 300
FunctionEnd

Function un.KillApp
  nsExec::Exec 'taskkill /IM ${APP_ID}.exe /T'
  Pop $0
  Sleep 800
  nsExec::Exec 'taskkill /IM ${APP_ID}.exe /F /T'
  Pop $0
  nsExec::Exec 'taskkill /IM ${LEGACY_APP_ID}.exe /F /T'
  Pop $0
  Sleep 300
FunctionEnd

Function .onInit
  Call CheckRuntime
FunctionEnd

Section "主程序 (Required)" SecMain
  SectionIn RO
  Call KillApp

  SetShellVarContext current
  SetOutPath $INSTDIR
  File "${SRCDIR}\${APP_ID}.exe"
  File "${SRCDIR}\NOTICE"
  File "/oname=LICENSE" "${LICENSEFILE}"
  WriteUninstaller "$INSTDIR\uninstall.exe"

  WriteRegStr HKCU "${APP_KEY}" "InstallDir" "$INSTDIR"

  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "${PRODUCT_NAME}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "${PRODUCT_PUBLISHER}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\${APP_ID}.exe,0"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "URLInfoAbout" "${PRODUCT_URL}"
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1

  ; 清理旧版本快捷方式（旧中文目录与快捷方式、旧英文搜索别名快捷方式、旧卸载快捷方式、历史桌面快捷方式）
  Delete "$SMPROGRAMS\${APP_ID}\${APP_ID}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\${PRODUCT_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\卸载 ${APP_ID}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\卸载 ${PRODUCT_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_ID}"
  Delete "$SMPROGRAMS\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${PRODUCT_NAME}\${PRODUCT_NAME}.lnk"
  Delete "$SMPROGRAMS\${PRODUCT_NAME}\卸载 ${PRODUCT_NAME}.lnk"
  RMDir "$SMPROGRAMS\${PRODUCT_NAME}"
  Delete "$DESKTOP\${PRODUCT_NAME}.lnk"
  Delete "$DESKTOP\${APP_ID}.lnk"
  Delete "$DESKTOP\${LEGACY_SEARCH_ALIAS}.lnk"

  ; 清理旧标识（SigXorTranslate）遗留：开始菜单目录与快捷方式、桌面快捷方式、
  ; 自启值、卸载项、应用键与旧安装目录（BRAND-08）
  Delete "$SMPROGRAMS\${LEGACY_APP_ID}\*.lnk"
  RMDir "$SMPROGRAMS\${LEGACY_APP_ID}"
  Delete "$SMPROGRAMS\${LEGACY_SIGXOR_SEARCH_ALIAS}.lnk"
  Delete "$DESKTOP\${LEGACY_APP_ID}.lnk"
  Delete "$DESKTOP\${LEGACY_SIGXOR_SEARCH_ALIAS}.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${LEGACY_APP_ID}"
  DeleteRegKey HKCU "${LEGACY_UNINSTALL_KEY}"
  DeleteRegKey HKCU "${LEGACY_APP_KEY}"
  Delete "${LEGACY_INSTALL_DIR}\${LEGACY_APP_ID}.exe"
  Delete "${LEGACY_INSTALL_DIR}\${LEGACY_APP_ID}.exe.bak"
  Delete "${LEGACY_INSTALL_DIR}\.update_ok"
  Delete "${LEGACY_INSTALL_DIR}\NOTICE"
  Delete "${LEGACY_INSTALL_DIR}\LICENSE"
  Delete "${LEGACY_INSTALL_DIR}\uninstall.exe"
  RMDir "${LEGACY_INSTALL_DIR}"

  ; 开始菜单目录统一为 SigxorTranslate（无空格），目录内只放「燧岚翻译.lnk」
  ; 一个启动快捷方式，不再创建英文搜索别名快捷方式。不创建卸载快捷方式，
  ; 卸载走 Windows「设置 > 应用」中的卸载项（BRAND-05）。
  CreateDirectory "$SMPROGRAMS\${APP_ID}"
  CreateShortcut "$SMPROGRAMS\${APP_ID}\${PRODUCT_NAME}.lnk" "$INSTDIR\${APP_ID}.exe"
SectionEnd

; /o：桌面快捷方式为可选组件，默认不勾选，安装器不得默认在桌面创建快捷方式
Section /o "桌面快捷方式" SecDesktop
  SetShellVarContext current
  CreateShortcut "$DESKTOP\${PRODUCT_NAME}.lnk" "$INSTDIR\${APP_ID}.exe"
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} "$(DESC_MAIN)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "$(DESC_DESKTOP)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  Call un.KillApp

  SetShellVarContext current
  Delete "$DESKTOP\${PRODUCT_NAME}.lnk"
  Delete "$DESKTOP\${APP_ID}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\${PRODUCT_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\${APP_ID}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\卸载 ${PRODUCT_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_ID}\卸载 ${APP_ID}.lnk"
  RMDir "$SMPROGRAMS\${APP_ID}"
  Delete "$SMPROGRAMS\${LEGACY_SEARCH_ALIAS}.lnk"
  Delete "$SMPROGRAMS\${PRODUCT_NAME}\${PRODUCT_NAME}.lnk"
  Delete "$SMPROGRAMS\${PRODUCT_NAME}\卸载 ${PRODUCT_NAME}.lnk"
  RMDir "$SMPROGRAMS\${PRODUCT_NAME}"

  ; 清理旧标识（SigXorTranslate）遗留的入口、自启值、卸载项与旧安装目录
  Delete "$SMPROGRAMS\${LEGACY_APP_ID}\*.lnk"
  RMDir "$SMPROGRAMS\${LEGACY_APP_ID}"
  Delete "$SMPROGRAMS\${LEGACY_SIGXOR_SEARCH_ALIAS}.lnk"
  Delete "$DESKTOP\${LEGACY_APP_ID}.lnk"
  Delete "$DESKTOP\${LEGACY_SIGXOR_SEARCH_ALIAS}.lnk"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${LEGACY_APP_ID}"
  DeleteRegKey HKCU "${LEGACY_UNINSTALL_KEY}"
  DeleteRegKey HKCU "${LEGACY_APP_KEY}"
  Delete "${LEGACY_INSTALL_DIR}\${LEGACY_APP_ID}.exe"
  Delete "${LEGACY_INSTALL_DIR}\${LEGACY_APP_ID}.exe.bak"
  Delete "${LEGACY_INSTALL_DIR}\.update_ok"
  Delete "${LEGACY_INSTALL_DIR}\NOTICE"
  Delete "${LEGACY_INSTALL_DIR}\LICENSE"
  Delete "${LEGACY_INSTALL_DIR}\uninstall.exe"
  RMDir "${LEGACY_INSTALL_DIR}"

  ; 取消开机自启（HKCU Run，键名与 AutostartHelper.AppName 一致），
  ; 用户数据目录 文档\FNSoftware\SigxorTranslate 保留不删。
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "${APP_ID}"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  DeleteRegKey HKCU "${APP_KEY}"

  Delete "$INSTDIR\${APP_ID}.exe"
  Delete "$INSTDIR\${APP_ID}.exe.bak"
  Delete "$INSTDIR\.update_ok"
  Delete "$INSTDIR\NOTICE"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
