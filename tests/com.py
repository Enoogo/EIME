import sys,subprocess,shutil
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'build'))
from native import OUT,APP,setup,run

def verify(app=APP):
    for arch in ['x86','x64']:
        env=setup(arch)
        work=OUT/arch
        dest=work/'comprobe.exe'
        cmd=[shutil.which('cl',path=env['PATH']),'/nologo','/O2','/MT','/EHsc','/std:c++17',
             '/utf-8','/DUNICODE','/D_UNICODE','/DNDEBUG',ROOT/'tests/ComProbe.cpp',
             '/Fe:'+str(dest),'/link','ole32.lib','uuid.lib','user32.lib']
        run(cmd,work,env)
        run([dest,app/('Eime'+arch+'.dll')],work,env)
if __name__=='__main__':verify(Path(sys.argv[1]).resolve() if len(sys.argv)>1 else APP)
