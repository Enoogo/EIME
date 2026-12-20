"""Deterministic synthetic dataset, isolated from the real user profile."""
from pathlib import Path
import sys,subprocess,os,shutil,random,datetime
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'build'))
from desktop import desktop,OUT,APP
def prepare():
    desktop(True)
    profile=OUT/'preview/EIME'
    if profile.exists():profile.rename(OUT/('preview-archive-'+__import__('uuid').uuid4().hex[:8]))
    shutil.copytree(ROOT/'defaults',profile,dirs_exist_ok=True)
    (profile/'stats').mkdir(exist_ok=True)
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
    (profile/'stats/demo.counts').write_text('\n'.join(sorted(counts))+'\n')
    for ym in set(t[:6] for t in times):
        (profile/'stats'/(ym+'.times')).write_text('\n'.join(sorted(t for t in times if t.startswith(ym))))
    for i in range(3):
        stamp=(datetime.datetime.combine(today,datetime.time(10,30))-datetime.timedelta(days=i+1)).strftime('%Y%m%d-%H%M%S-100')
        shutil.copytree(ROOT/'defaults',profile/'backups'/stamp,dirs_exist_ok=True)
    return profile
if __name__=='__main__':
    prepare()
    res=subprocess.run([str(APP/'Preview.exe')],cwd=APP,timeout=90,creationflags=subprocess.CREATE_NO_WINDOW)
    sys.exit(res.returncode)
