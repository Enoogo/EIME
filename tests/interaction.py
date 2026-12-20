import os, sys, shutil, subprocess, time, uuid
from pathlib import Path
from preview import ROOT, APP, OUT,prepare
from engine import isolated
isolated(APP)
profile=prepare()
report=subprocess.run([APP/'Preview.exe','/test-stats'],check=True,timeout=30,capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
print(report.stdout.decode('ascii',errors='replace'))
# A new synthetic desktop profile keeps previous test results independent.
target=OUT/('gui-'+uuid.uuid4().hex[:8])
target.mkdir()
for path in APP.iterdir():
    if path.is_file():shutil.copyfile(path,target/path.name)
    else:shutil.copytree(path,target/path.name)
shutil.copyfile(ROOT/'tests/interaction.js',target/'preview.js')
for path in (ROOT/'Pictures').glob('test-*.png'):
    path.rename(OUT/(uuid.uuid4().hex+'.png'))
subprocess.run([str(target/'Preview.exe')],cwd=target,timeout=120,check=True,creationflags=subprocess.CREATE_NO_WINDOW)
assert (ROOT/'Pictures/test-success.png').exists(),'see Pictures/test-failure.png'
(ROOT/'Pictures/test-success.png').rename(OUT/('pass-'+uuid.uuid4().hex+'.png'))
import yaml
s=lambda name:yaml.safe_load((profile/'build'/name).read_text(encoding='utf8'))
d=s('default.yaml')
w=s('weasel.yaml')['style']
l=s('luna_pinyin_simp.schema.yaml')
assert d['menu']['page_size']==7 and d['ascii_composer']['switch_key']['Shift_R']=='commit_code'
assert w['horizontal'] and w['color_scheme']=='azure' and w['layout']['margin_x']==21 and w['layout']['margin_y']==17
assert 'lua_translator@*eime_count' in l['engine']['translators']
assert '春日来信' in (profile/'custom_emoji.dict.yaml').read_text(encoding='utf8')
print('GUI settings, charts and Rime config OK')
print('algebra',l['speller']['algebra'][:4])
# Verify deployment of both tables with a real engine process.
from engine import probe
exe=probe('x64')
env=dict(os.environ,APPDATA=str(profile.parent),TEMP=str(profile.parent/'local'),TMP=str(profile.parent/'local'))
proc=subprocess.Popen([target/'EimeServer.exe'],env=env,cwd=target,creationflags=subprocess.CREATE_NO_WINDOW)
try:
    subprocess.run([exe,'custom'],env=env,cwd=target,check=True,timeout=30)
finally:
    if proc.poll() is None:
        subprocess.run([target/'EimeServer.exe','/q'],env=env,cwd=target,timeout=10,check=True)
        assert proc.wait(timeout=10)==0
