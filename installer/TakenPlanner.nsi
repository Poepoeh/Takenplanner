; TakenPlanner installatiescript (NSIS 3)
Unicode true
SetCompressor /SOLID lzma

!define APPNAME     "TakenPlanner"
!define DISPLAYNAME "Servicekantoor Schoonmaak Taakplanner"
!define COMPANY     "FairClean"
!ifndef VERSION
  !define VERSION   "1.1.1"
!endif
!define UNINSTKEY   "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPNAME}"

Name "${DISPLAYNAME} ${VERSION}"
OutFile "..\dist\TakenPlanner-Setup-${VERSION}.exe"
InstallDir "$PROGRAMFILES64\${APPNAME}"
InstallDirRegKey HKLM "Software\${APPNAME}" "InstallDir"
RequestExecutionLevel admin
BrandingText "${DISPLAYNAME} ${VERSION}"

VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1043 "ProductName" "${DISPLAYNAME}"
VIAddVersionKey /LANG=1043 "CompanyName" "${COMPANY}"
VIAddVersionKey /LANG=1043 "FileDescription" "${DISPLAYNAME} installatie"
VIAddVersionKey /LANG=1043 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1043 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1043 "LegalCopyright" "${COMPANY}"

!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"

!define MUI_ICON "app.ico"
!define MUI_UNICON "app.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\TakenPlanner.exe"
!define MUI_FINISHPAGE_RUN_TEXT "${DISPLAYNAME} nu starten"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "LICENSE-nl.txt"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Dutch"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "${DISPLAYNAME} vereist een 64-bits versie van Windows (10 of nieuwer)."
    Abort
  ${EndIf}
  SetRegView 64
FunctionEnd

Function un.onInit
  SetRegView 64
FunctionEnd

Section "${DISPLAYNAME} (vereist)" SecMain
  SectionIn RO
  ; Sluit een eventueel draaiende versie af voordat bestanden worden overschreven
  nsExec::Exec 'taskkill /F /IM TakenPlanner.exe'
  Sleep 500

  SetOutPath "$INSTDIR"
  File "..\publish\TakenPlanner.exe"
  File "LICENSE-nl.txt"
  File "LICENSE-lettertypen.txt"

  ; Gedeelde gegevensmap waarin alle Windows-gebruikers van deze pc mogen schrijven (Users = S-1-5-32-545)
  SetShellVarContext all
  CreateDirectory "$APPDATA\${APPNAME}"
  nsExec::Exec 'icacls "$APPDATA\${APPNAME}" /grant *S-1-5-32-545:(OI)(CI)M /T /Q'

  ; Startmenu (voor alle gebruikers)
  Delete "$SMPROGRAMS\${APPNAME}.lnk" ; naam van versie 1.0/1.1
  CreateShortcut "$SMPROGRAMS\${DISPLAYNAME}.lnk" "$INSTDIR\TakenPlanner.exe" "" "$INSTDIR\TakenPlanner.exe" 0

  WriteRegStr HKLM "Software\${APPNAME}" "InstallDir" "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  ; Programma's en onderdelen
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayName" "${DISPLAYNAME}"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr   HKLM "${UNINSTKEY}" "Publisher" "${COMPANY}"
  WriteRegStr   HKLM "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\TakenPlanner.exe"
  WriteRegStr   HKLM "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr   HKLM "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr   HKLM "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "EstimatedSize" 68000
SectionEnd

Section "Snelkoppeling op het bureaublad" SecDesktop
  SetShellVarContext all
  Delete "$DESKTOP\${APPNAME}.lnk"
  CreateShortcut "$DESKTOP\${DISPLAYNAME}.lnk" "$INSTDIR\TakenPlanner.exe" "" "$INSTDIR\TakenPlanner.exe" 0
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} "Het programma ${DISPLAYNAME}."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Plaatst een snelkoppeling naar ${DISPLAYNAME} op het bureaublad van alle gebruikers."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  nsExec::Exec 'taskkill /F /IM TakenPlanner.exe'
  Sleep 500
  SetShellVarContext all
  Delete "$INSTDIR\TakenPlanner.exe"
  Delete "$INSTDIR\LICENSE-nl.txt"
  Delete "$INSTDIR\LICENSE-lettertypen.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir  "$INSTDIR"
  Delete "$SMPROGRAMS\${DISPLAYNAME}.lnk"
  Delete "$DESKTOP\${DISPLAYNAME}.lnk"
  Delete "$SMPROGRAMS\${APPNAME}.lnk"
  Delete "$DESKTOP\${APPNAME}.lnk"

  ${IfNot} ${Silent}
    MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 \
      "Wilt u ook alle gegevens (projecten, taken, gebruikers) verwijderen?$\r$\n$\r$\nKies 'Nee' om de gegevens te bewaren voor een latere installatie." \
      IDNO keepdata
    RMDir /r "$APPDATA\${APPNAME}"
  keepdata:
  ${EndIf}

  DeleteRegKey HKLM "${UNINSTKEY}"
  DeleteRegKey HKLM "Software\${APPNAME}"
SectionEnd
