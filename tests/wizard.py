"""Capture only our own NSIS directory page. No installation section or elevation code."""
from pathlib import Path
import sys,os,subprocess
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'build'))
from native import ROOT,OUT,TOOLS,VERSION,run
from desktop import CSC
def preview():
    run([CSC,'/nologo','/target:winexe','/r:System.Drawing.dll','/out:'+str(OUT/'WizardShot.exe'),ROOT/'tests/WizardShot.cs'])
    source=(ROOT/'installer/EIME.nsi').read_text(encoding='utf8')
    page=source[source.index('!define MUI_DIRECTORYPAGE_TEXT_TOP'):source.index('!define MUI_PAGE_CUSTOMFUNCTION_LEAVE')]
    nsis=r'''Unicode true
Target amd64-unicode
RequestExecutionLevel user
!include "MUI2.nsh"
Name "EIME · Enoogo IME"
Caption "EIME · Enoogo IME 安装"
OutFile "EimeWizardPreview.exe"
InstallDir "D:\应用程序\EIME"
BrandingText "Enoogo IME   ·   ${VERSION}"
!define MUI_ICON "..\native\resource\eime.ico"
''' +page+r'''
!define MUI_PAGE_CUSTOMFUNCTION_SHOW Capture
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
Function Capture
  Exec '"$EXEDIR\WizardShot.exe" $HWNDPARENT "$EXEDIR\..\Pictures\install.png"'
FunctionEnd
Section
  AddSize 26000
  Quit
SectionEnd
'''
    (OUT/'WizardPreview.nsi').write_text(nsis,encoding='utf8')
    run([TOOLS/'nsis/Bin/makensis.exe','/V2','/INPUTCHARSET','UTF8','/DVERSION='+VERSION,OUT/'WizardPreview.nsi'])
    result=subprocess.run([OUT/'EimeWizardPreview.exe'],cwd=OUT,timeout=20)
    assert result.returncode in (0,1) and (ROOT/'Pictures/install.png').is_file()
if __name__=='__main__':preview()
