import os, sys, shutil, subprocess, time, uuid
from pathlib import Path
from preview import ROOT, APP, OUT,prepare
from engine import isolated
isolated(APP)
profile=prepare()
report=subprocess.run([APP/'Preview.exe','/test-stats'],check=True,timeout=30,capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
print(report.stdout.decode('ascii',errors='replace'))
profile=prepare()
target=APP
result=subprocess.run([APP/'Preview.exe','/test-ui'],timeout=120,capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
print((result.stdout+result.stderr).decode('mbcs',errors='replace'))
result.check_returncode()
import yaml
s=lambda name:yaml.safe_load((profile/'build'/name).read_text(encoding='utf8'))
d=s('default.yaml')
w=s('weasel.yaml')['style']
l=s('luna_pinyin_simp.schema.yaml')
assert d['menu']['page_size']==7 and d['ascii_composer']['switch_key']['Shift_R']=='commit_code'
assert w['horizontal'] and w['color_scheme']=='azure' and w['layout']['margin_x']==21 and w['layout']['margin_y']==17
assert 'lua_translator@*eime_count' in l['engine']['translators']
assert 'stroke_tab' not in l.get('eime',{})
assert l['engine']['processors'].count('lua_processor@*eime_stroke')==1
assert '春日来信' in (profile/'custom_emoji.dict.yaml').read_text(encoding='utf8')
print('GUI settings, charts and Rime config OK')
print('algebra',l['speller']['algebra'][:4])
# Verify deployment of both tables with a real engine process.
from engine import probe
exe=probe('x64')
env=dict(os.environ,APPDATA=str(profile.parent),TEMP=str(profile.parent/'local'),TMP=str(profile.parent/'local'))
proc=subprocess.Popen([target/'EimeServer.exe'],env=env,cwd=target,creationflags=subprocess.CREATE_NO_WINDOW)
try:
    subprocess.run([exe,'no-tab'],env=env,cwd=target,check=True,timeout=30)
    subprocess.run([exe,'custom'],env=env,cwd=target,check=True,timeout=30)
    env['EIME_TEST_PID']=str(proc.pid)
    with (OUT/'live-test.log').open('wb') as log:
        result=subprocess.run([APP/'Preview.exe','/test-live'],env=env,timeout=120,stdout=log,stderr=log,creationflags=subprocess.CREATE_NO_WINDOW)
    print((OUT/'live-test.log').read_bytes().decode('mbcs',errors='replace'))
    result.check_returncode()
    subprocess.run([exe,'custom'],env=env,cwd=target,check=True,timeout=30)
finally:
    if proc.poll() is None or 'EIME_TEST_PID' in env:
        subprocess.run([target/'EimeServer.exe','/q'],env=env,cwd=target,timeout=10,check=True)
        assert proc.wait(timeout=10)==0
