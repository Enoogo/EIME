"""Exercise actual tray command routing in a fresh profile with a no-UI test target."""
import sys,uuid,shutil,os,time,subprocess
from engine import ROOT,APP,OUT,probe,run
from desktop import CSC

def test():
    from engine import isolated
    isolated(APP)
    area=OUT/('menu-'+uuid.uuid4().hex[:8])
    area.mkdir()
    env=dict(os.environ,APPDATA=str(area),TEMP=str(area),TMP=str(area))
    for f in ['EimeServer.exe','EimeDeploy.exe','rime.dll']:
        shutil.copyfile(APP/f,area/f)
    for f in ['data','defaults']:shutil.copytree(APP/f,area/f)
    run([CSC,'/nologo','/target:winexe','/out:'+str(area/'EIME.exe'),ROOT/'tests/MenuTarget.cs'])
    exe=probe('x64')
    run([area/'EimeDeploy.exe','/quiet'],area,env)
    assert 'display_tray_icon: true' in (area/'EIME/build/weasel.yaml').read_text(encoding='utf8')
    server=subprocess.Popen([area/'EimeServer.exe'],cwd=area,env=env,creationflags=subprocess.CREATE_NO_WINDOW)
    try:
        subprocess.run([exe,'menu'],cwd=area,env=env,timeout=30,check=True)
        for _ in range(40):
            if (area/'routes.txt').exists() and len((area/'routes.txt').read_text().splitlines())>=7:break
            time.sleep(.25)
        items=(area/'routes.txt').read_text().splitlines()
        assert sorted(items)==sorted(['/home','/dict','/stats','/expert','/options','/backup','/storage']),items
        print('Native menu routes OK:',items)
    finally:
        if server.poll() is None:
            run([area/'EimeServer.exe','/q'],area,env)
            assert server.wait(timeout=15)==0
if __name__=='__main__':test()
