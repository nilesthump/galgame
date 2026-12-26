; Compiled by installer.ps1 from a clean copy of the verified portable ZIP.
Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
!include "MUI2.nsh"
!include "x64.nsh"
!include "FileFunc.nsh"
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

; Windows locks the running setup image. Give the installed uninstaller a
; read-only, share-delete handle, never a path or a shell command to delete.
Function .onInstSuccess
    StrCpy $0 "$EXEPATH"
    System::Call 'kernel32::CreateFileW(w r0, i 0x80000000, i 5, p 0, i 3, i 0x00200000, p 0) p.r1'
    StrCmp $1 -1 done
    System::Call 'kernel32::SetHandleInformation(p r1, i 1, i 1) i.r0'
    StrCmp $0 0 close
    ; STARTUPINFO and PROCESS_INFORMATION for the 32-bit NSIS stub.
    System::Alloc 68
    Pop $2
    System::Alloc 16
    Pop $3
    StrCmp $2 0 free
    StrCmp $3 0 free
    System::Call '*$2(i 68)'
    StrCpy $0 "$INSTDIR\Uninstall.exe"
    StrCpy $4 '"$0" /AfterHoursSetup=$1 _?=$INSTDIR'
    System::Call 'kernel32::CreateProcessW(w r0, w r4, p 0, p 0, i 1, i 0, p 0, p 0, p r2, p r3) i.r5'
    StrCmp $5 0 free
    System::Call '*$3(p .r6, p .r7)'
    System::Call 'kernel32::CloseHandle(p r6)'
    System::Call 'kernel32::CloseHandle(p r7)'
free:
    System::Free $2
    System::Free $3
close:
    System::Call 'kernel32::CloseHandle(p r1)'
done:
FunctionEnd

Function un.onInit
    ${GetParameters} $0
    StrCpy $1 $0 17
    StrCmp $1 "/AfterHoursSetup=" 0 normal
    ; Exit this branch without ever running uninstall actions, even on error.
    StrCpy $1 $0 "" 17
    System::Call 'kernel32::GetHandleInformation(p r1, *i .r2) i.r3'
    StrCmp $3 0 done
    IntOp $2 $2 & 1
    StrCmp $2 1 0 done
    ; Refuse unrelated inherited handles (for example, redirected log files).
    System::Call 'kernel32::GetFinalPathNameByHandleW(p r1, w .r4, i ${NSIS_MAX_STRLEN}, i 0) i.r3'
    StrCmp $3 0 done
    IntCmp $3 ${NSIS_MAX_STRLEN} done +1 done
    ClearErrors
    GetDLLVersion "$4" $5 $6
    IfErrors done
    !searchparse "${FileVersion}" "" VYear "." VMonth "." VPatch "."
    IntOp $7 ${VYear} << 16
    IntOp $7 $7 | ${VMonth}
    IntOp $8 ${VPatch} << 16
    StrCmp $5 $7 0 done
    StrCmp $6 $8 0 done
    ; ReOpenFile targets the same object even if its name has been reused.
    ; Retry briefly while setup exits, then leave locked/read-only files alone.
    StrCpy $2 100
retry:
    System::Call 'kernel32::ReOpenFile(p r1, i 0x10000, i 5, i 0x04000000) p.r3'
    StrCmp $3 -1 0 remove
    Sleep 100
    IntOp $2 $2 - 1
    IntCmp $2 0 done done retry
remove:
    System::Call 'kernel32::CloseHandle(p r3)'
done:
    Quit
normal:
FunctionEnd

Section
    ClearErrors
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
    IfErrors 0 +2
    Abort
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
