"""Compile the WebView2 host using the .NET Framework compiler included with Windows."""
from pathlib import Path
import sys,os,shutil,subprocess
from native import APP,ROOT,OUT,TOOLS,VERSION,run
CSC=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
WV=TOOLS/'webview2'
def desktop(preview=False):
    APP.mkdir(parents=True,exist_ok=True)
    os.chdir(ROOT)
    icon=ROOT/'native/resource/eime.ico'
    if not icon.exists() or icon.stat().st_mtime<(ROOT/'build\\icon.cs').stat().st_mtime:
        run([CSC,'/nologo','/utf8output','/out:out\\icon.exe','/r:System.Drawing.dll','build\\icon.cs'])
        run([OUT/'icon.exe'])
    (OUT/'Version.cs').write_text('using System.Reflection;\n[assembly:AssemblyTitle("EIME")]\n[assembly:AssemblyProduct("Enoogo IME")]\n[assembly:AssemblyVersion("'+VERSION+'.0")]\n')
    files=list(Path('desktop').glob('*.cs'))+[OUT/'Version.cs']
    args=['/target:winexe','/out:out\\app\\EIME.exe']
    if preview:
        files.extend(['tests\\Preview.cs','tests\\StatsProbe.cs'])
        args=['/target:exe','/define:PREVIEW','/out:out\\app\\Preview.exe']
        shutil.copyfile('tests/preview.js','out/app/preview.js')
    libs=[WV/'lib/net462'/('Microsoft.Web.WebView2.'+a+'.dll') for a in ['Core','WinForms']]
    for path in libs+[WV/'runtimes/win-x64/native/WebView2Loader.dll']:
        shutil.copyfile(path,APP/path.name)
    run([CSC,'/nologo','/utf8output','/platform:x64','/optimize+','/codepage:65001','/win32manifest:desktop\\app.manifest',
         '/win32icon:'+str(icon),*args,*['/r:'+str(p) for p in libs],'/r:System.Windows.Forms.dll',
         '/r:System.Drawing.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll','/r:System.Core.dll','/r:System.dll',*files])
    for name in ('ui','defaults','licenses'):
        shutil.copytree(ROOT/name,APP/name,dirs_exist_ok=True)
    shutil.copyfile(ROOT/'LICENSE',APP/'LICENSE.txt')
if __name__=='__main__': desktop('--preview' in sys.argv)
