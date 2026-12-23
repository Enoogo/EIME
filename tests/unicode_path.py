"""Run deployment, an engine session, candidate lookup and counting under non-ACP paths."""
from pathlib import Path
import sys,subprocess,os,shutil,uuid
from engine import ROOT,APP,OUT,isolated,probe

def verify(app=APP):
    isolated(app)
    folder=OUT/('unicode-'+uuid.uuid4().hex[:8])
    target=folder/'应用程序 (中文) 🚀'/'EIME'
    shutil.copytree(app,target)
    env=dict(os.environ,APPDATA=str(folder/'资料 👩'),TMP=str(folder),TEMP=str(folder))
    print('Test: Unicode program and profile directories',flush=True)
    deploy=subprocess.run([target/'EimeDeploy.exe','/quiet'],cwd=target,env=env,timeout=65)
    user=Path(env['APPDATA'])/'EIME'
    print('Deployer exit',deploy.returncode,'files',len(list(user.glob('*'))),'compiled',len(list((user/'build').glob('*'))))
    assert deploy.returncode==0
    # This is a disposable copy. Once deployed, neither stroke mode may
    # reopen the source dictionary or require a second full index.
    for name in ('stroke.prism.bin','stroke.table.bin','stroke.reverse.bin'):
        assert (user/'build'/name).stat().st_size>0
    (target/'data/stroke.dict.yaml').rename(folder/'source-after-deployment.yaml')
    exe=probe('x64')
    server=subprocess.Popen([target/'EimeServer.exe'],cwd=target,env=env,creationflags=subprocess.CREATE_NO_WINDOW)
    try:
        subprocess.run([exe,'standard'],cwd=target,env=env,check=True,timeout=45)
        subprocess.run([exe,'no-tab'],cwd=target,env=env,check=True,timeout=45)
        print('Both backtick modes work using deployed indexes alone')
    finally:
        if server.poll() is None:
            subprocess.run([target/'EimeServer.exe','/q'],cwd=target,env=env,check=True,timeout=15)
            assert server.wait(timeout=15)==0
    assert list((user/'stats').glob('*.counts'))
    print('Unicode path checks passed')
if __name__=='__main__':verify(Path(sys.argv[1]).resolve() if len(sys.argv)>1 and not sys.argv[1].startswith('--') else APP)
