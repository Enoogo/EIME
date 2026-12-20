"""Validate setup destinations without writing to a real install or changing permissions."""
from pathlib import Path
import subprocess,uuid
ROOT=Path(__file__).resolve().parents[1]
area=ROOT/'out'/('location-'+uuid.uuid4().hex[:8])
area.mkdir()
blank=area/'空白目录 With Spaces'
blank.mkdir()
unrelated=area/'occupied'
unrelated.mkdir()
(unrelated/'keep.txt').write_text('unchanged')
def check(folder,ok):
    p=subprocess.run([ROOT/'out/EimeLocation.exe','check',str(folder)],creationflags=subprocess.CREATE_NO_WINDOW)
    assert (p.returncode==0)==ok,(folder,p.returncode)
check(blank,True)
check(area/'另一个位置 (2)'/'EIME',True)
check(unrelated,False)
check(area.anchor,False)
check(area/('a'*175),False)
check(area/'CON',False)
check(area/'%TEMP%',False)
assert (unrelated/'keep.txt').read_text()=='unchanged'
assert not list(blank.iterdir())
print('Installer path checks passed, including Unicode, spaces and occupied directories')
