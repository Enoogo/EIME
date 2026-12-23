"""Exercise a disposable EIME instance. Does not register a TIP, simulate OS input, or start Weasel."""
from pathlib import Path
import os,sys,subprocess,time,tempfile,shutil
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'build'))
from native import OUT,APP,setup,run

def isolated(app):
    """Never attach a probe to a daily-use service, including earlier EIME builds."""
    import uuid
    for name in ['EimeServer.exe','EimeDeploy.exe']:
        blob=(app/name).read_bytes()
        if 'EIME_TEST_SESSION'.encode('utf-16le') not in blob:
            raise RuntimeError('This binary lacks session isolation: '+name)
    os.environ['EIME_TEST_SESSION']=uuid.uuid4().hex

def probe(arch):
    work=OUT/arch
    env=setup(arch)
    dest=work/'probe.exe'
    cmd=[shutil.which('cl',path=env['PATH']),'/nologo','/O2','/MT','/EHsc','/std:c++17',
         '/utf-8','/DUNICODE','/D_UNICODE','/DBOOST_ALL_NO_LIB','/DNDEBUG',
         ROOT/'tests/Probe.cpp',*list((work/'WeaselIPC').glob('*.obj')),work/'boost.lib',
         '/Fe:'+str(dest),'/link','advapi32.lib','user32.lib','ole32.lib','shell32.lib']
    run(cmd,work,env)
    return dest

def engine(app=APP):
    isolated(app)
    import uuid
    folder=OUT/('smoke-'+uuid.uuid4().hex[:8])
    folder.mkdir()
    env=dict(os.environ,APPDATA=str(folder),TEMP=str(folder),TMP=str(folder))
    tools=[probe(a) for a in ('x64','x86')]
    print('profile',folder,flush=True)
    run([app/'EimeDeploy.exe','/quiet'],folder,env)
    proc=subprocess.Popen([app/'EimeServer.exe'],cwd=folder,env=env,creationflags=subprocess.CREATE_NO_WINDOW)
    try:
        for i,p in enumerate(tools):
            result=subprocess.run([str(p)]+(['benchmark'] if i==1 else []),env=env,timeout=55)
            if result.returncode:raise RuntimeError((result.returncode,proc.poll()))
            subprocess.run([p,'stroke-benchmark'],cwd=folder,env=env,timeout=55,check=True)
        time.sleep(2.2)
        print(subprocess.check_output(['tasklist','/FI','PID eq '+str(proc.pid)]).decode('mbcs',errors='replace'))
    finally:
        if proc.poll() is None:
            run([app/'EimeServer.exe','/q'],folder,env)
            print('Server exit:',proc.wait(timeout=15))
    counts=[list(map(int,l.split())) for p in (folder/'EIME/stats').glob('*.counts') for l in p.read_text().splitlines()]
    print('Counts:',counts)
    # Each client adds 100 standalone and 100 filtered characters.
    # Count strokes and pinyin once each. Backtick and selection keys are commands.
    assert sum(r[1] for r in counts)==204+2*200
    assert sum(r[2]-r[3] for r in counts)==524+2*(400+800)
    for log in (folder/'rime.eime').glob('*.log'):
        assert b'updated property: _eime_stroke_' not in log.read_bytes(), 'Per-stroke log traffic'
if __name__=='__main__':engine(Path(sys.argv[1]).resolve() if len(sys.argv)>1 else APP)
