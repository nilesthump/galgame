; Compiled by installer.ps1 from a clean copy of the verified portable ZIP.
Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
!include "MUI2.nsh"
!include "x64.nsh"
!define Product "零点续币"
!define UninstallKey "Software\Microsoft\Windows\CurrentVersion\Uninstall\AfterHours"

Name "${Product} ${VersionTag}"
OutFile "AfterHours-${VersionTag}-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\AfterHours"
InstallDirRegKey HKCU "${UninstallKey}" "InstallLocation"

VIProductVersion "${FileVersion}"
VIAddVersionKey "ProductName" "${Product}"
VIAddVersionKey "ProductVersion" "${VersionTag}"
VIAddVersionKey "FileDescription" "${Product} · Windows x64"
VIAddVersionKey "FileVersion" "${FileVersion}"
VIAddVersionKey "LegalCopyright" "nilesthump"

!define MUI_ICON "icon.ico"
!define MUI_UNICON "icon.ico"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\AfterHours.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Function .onInit
    ${IfNot} ${RunningX64}
        MessageBox MB_OK|MB_ICONSTOP "本游戏需要 64 位 Windows。" /SD IDOK
        Abort
    ${EndIf}
FunctionEnd

Section
    SetOutPath "$INSTDIR"
    File /r "payload\*"
    SetOutPath "$INSTDIR"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\${Product}.lnk" "$INSTDIR\AfterHours.exe" "" "$INSTDIR\AfterHours.exe" 0
    WriteRegStr HKCU "${UninstallKey}" "DisplayName" "${Product}"
    WriteRegStr HKCU "${UninstallKey}" "DisplayVersion" "${VersionTag}"
    WriteRegStr HKCU "${UninstallKey}" "DisplayIcon" "$INSTDIR\AfterHours.exe"
    WriteRegStr HKCU "${UninstallKey}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UninstallKey}" "Publisher" "nilesthump"
    WriteRegStr HKCU "${UninstallKey}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegDWORD HKCU "${UninstallKey}" "NoModify" 1
    WriteRegDWORD HKCU "${UninstallKey}" "NoRepair" 1
SectionEnd

Section "Uninstall"
    ; Only remove files that shipped in this build. Keep user extensions.
    !include "remove.nsh"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    ReadRegStr $0 HKCU "${UninstallKey}" "InstallLocation"
    ${If} $0 == $INSTDIR
        Delete "$SMPROGRAMS\${Product}.lnk"
        DeleteRegKey HKCU "${UninstallKey}"
    ${EndIf}
SectionEnd
