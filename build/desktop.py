"""Compile the native WPF settings window using the .NET Framework compiler included with Windows."""
from pathlib import Path
import sys,os,shutil,subprocess
from native import APP,ROOT,OUT,TOOLS,run
from branding import assembly
CSC=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
WPF=CSC.parent/'WPF'
def desktop(preview=False):
    APP.mkdir(parents=True,exist_ok=True)
    os.chdir(ROOT)
    icon=ROOT/'native/resource/eime.ico'
    if not icon.exists() or icon.stat().st_mtime<(ROOT/'build\\icon.cs').stat().st_mtime:
        run([CSC,'/nologo','/utf8output','/out:out\\icon.exe','/r:System.Drawing.dll','build\\icon.cs'])
        run([OUT/'icon.exe'])
    files=list(Path('desktop').glob('*.cs'))+[assembly('EIME','EIME')]
    args=['/target:winexe','/out:out\\app\\EIME.exe']
    if preview:
        files.extend(['tests\\Preview.cs','tests\\StatsProbe.cs'])
        args=['/target:exe','/define:PREVIEW','/out:out\\app\\Preview.exe']
    libs=[WPF/(a+'.dll') for a in ['WindowsBase','PresentationCore','PresentationFramework']]
    libs+=['System.Xaml.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','System.Xml.dll','Microsoft.CSharp.dll']
    for name in ('preferences.json','icons.json','en.json'):
        args.append('/resource:desktop/'+name+','+name)
    # Prefer the smaller WOW64 UI heap. The engine and both TSF clients
    # retain their required architecture and are invoked out of process.
    run([CSC,'/nologo','/utf8output','/platform:anycpu32bitpreferred','/optimize+','/codepage:65001','/win32manifest:desktop\\app.manifest',
         '/win32icon:'+str(icon),*args,*['/r:'+str(p) for p in libs],'/r:System.Windows.Forms.dll',
         '/r:System.Drawing.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll','/r:System.Core.dll','/r:System.dll',*files])
    for name in ('defaults','licenses'):
        shutil.copytree(ROOT/name,APP/name,dirs_exist_ok=True)
    shutil.copyfile(ROOT/'LICENSE',APP/'LICENSE.txt')
if __name__=='__main__': desktop('--preview' in sys.argv)
