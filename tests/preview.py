"""Deterministic synthetic dataset, isolated from the real user profile."""
from pathlib import Path
import sys,subprocess,os,shutil,random,datetime
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'build'))
from desktop import desktop,OUT,APP
def prepare():
    desktop(True)
    os.environ["EIME_TEST_SESSION"]=__import__("uuid").uuid4().hex
    profile=OUT/'preview/EIME'
    if profile.parent.exists():profile.parent.rename(OUT/('preview-archive-'+__import__('uuid').uuid4().hex[:8]))
    shutil.copytree(ROOT/'defaults',profile,dirs_exist_ok=True)
    (profile/'stats').mkdir(exist_ok=True)
    # Exercise the normal storage proportions with unpersonalized build data.
    # The copied public dictionary and cache stay inside the disposable preview.
    (profile/'build').mkdir(exist_ok=True)
    shutil.copyfile(APP/'data/luna_pinyin.dict.yaml',profile/'build/luna_pinyin.dict.yaml')
    cache=profile.parent/'local'
    cache.mkdir(exist_ok=True)
    (cache/'example.cache').write_bytes(bytes(384*1024))
    (profile/'sync').mkdir(exist_ok=True)
    (profile/'sync/example.txt').write_bytes(bytes(128))
    rng=random.Random(131)
    today=datetime.date.today()
    counts=[]; times=[]
    for d in range(60):
        day=today-datetime.timedelta(days=59-d)
        for i in range(rng.randint(25,105)):
            minute=8*60+rng.randrange(800)
            dt=day.strftime('%Y%m%d')+f'{minute//60:02d}{minute%60:02d}'
            w=rng.randrange(1,96)
            counts.append(f'{dt} {w} {int(w*rng.uniform(1.6,3.1))} 0')
            times.extend(dt+str(rng.randrange(10000,59000)) for _ in range(22))
    for ym in set(t[:6] for t in counts):
        (profile/'stats'/(ym+'.counts')).write_text('\n'.join(sorted(t for t in counts if t.startswith(ym)))+'\n')
    for ym in set(t[:6] for t in times):
        (profile/'stats'/(ym+'.times')).write_text('\n'.join(sorted(t for t in times if t.startswith(ym))))
    for i in range(3):
        stamp=(datetime.datetime.combine(today,datetime.time(10,30))-datetime.timedelta(days=i+1)).strftime('%Y%m%d-%H%M%S-100')
        shutil.copytree(ROOT/'defaults',profile/'backups'/stamp,dirs_exist_ok=True)
    # Match the release format for the demo data. These are synthetic phrases.
    script=("""
Add-Type -AssemblyName System.Security
$bytes=[System.Text.Encoding]::UTF8.GetBytes("nihao`tSpace`nshurufa`t1`njintian`tSpace`n")
$blob=[System.Security.Cryptography.ProtectedData]::Protect($bytes,$null,[System.Security.Cryptography.DataProtectionScope]::CurrentUser)
[Convert]::ToBase64String($blob)
""")
    blob=subprocess.check_output(['powershell.exe','-NoProfile','-NonInteractive','-Command',script],creationflags=subprocess.CREATE_NO_WINDOW).decode().strip()
    for ym in set(t[:6] for t in counts):
        dayset=sorted(set(t[:12] for t in counts if t.startswith(ym)))
        (profile/'stats'/(ym+'.pinyin')).write_text('\n'.join(t+' '+blob for t in dayset)+'\n')
    (profile/'composition-review.txt').write_text('enabled')
    return profile
if __name__=='__main__':
    failure=ROOT/'Pictures/failure.png'
    if failure.is_file():
        failure.rename(OUT/('preview-error-'+__import__('uuid').uuid4().hex[:8]+'.png'))
    prepare()
    begin=__import__('time').time()-2
    res=subprocess.run([str(APP/'Preview.exe')],cwd=APP,timeout=90,capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
    print((res.stdout+res.stderr).decode('mbcs',errors='replace'))
    assert not (ROOT/'Pictures/failure.png').exists(), 'Preview failed; see Pictures/failure.png'
    assert res.returncode==0
    for name in ('overview','stroke','dictionary','editor','options','shortcuts','expert','backup','storage',
                 'storage-files','stats','minute','histogram','rhythm','details',
                 'chart-settings','hover','point','timing','appearance','legacy','calendar','point-raw'):
        image=ROOT/'Pictures'/(name+'.png')
        assert image.stat().st_mtime>=begin and image.stat().st_size>1024,name
    sys.exit(res.returncode)
