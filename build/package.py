"""Assemble an allowlisted payload and verify it after extracting the NSIS archive."""
from pathlib import Path
import os,sys,subprocess,shutil,hashlib,re,uuid
from native import ROOT,APP,OUT,TOOLS,VERSION,run
from branding import PUBLISHER,assembly
DIST=ROOT/'dist'
def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()
def shared_data(dest):
    """Keep the hook in shared data so upgrades need no user patch rewrites."""
    shutil.copytree(TOOLS/'reference/data',dest,dirs_exist_ok=True,ignore=shutil.ignore_patterns('preview'))
    (dest/'lua').mkdir(exist_ok=True)
    shutil.copyfile(ROOT/'shared/lua/eime_stroke.lua',dest/'lua/eime_stroke.lua')
    with (dest/'luna_pinyin_simp.schema.yaml').open('a',encoding='utf-8',newline='\n') as schema:
        schema.write('\n# EIME: query the deployed stroke dictionary from the active menu.\n'
                     'engine:\n  processors/+:\n    - lua_processor@*eime_stroke\n')

def package():
    os.chdir(ROOT)
    assert re.fullmatch(r'\d+\.\d+\.\d+',VERSION)
    DIST.mkdir(exist_ok=True)
    from desktop import CSC
    run([CSC,'/nologo','/utf8output','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
         '/out:'+str(OUT/'EimeLocation.exe'),ROOT/'installer/Location.cs',assembly('EimeLocation','EIME 安装路径检查')])
    run([sys.executable,'tests/location.py'])
    payload=OUT/'payload'
    if payload.exists():
        assert payload.resolve().parent==OUT.resolve() and not payload.is_symlink()
        payload.rename(OUT/('payload-'+uuid.uuid4().hex[:8]))
    payload.mkdir()
    for f in ['EIME.exe','EimeServer.exe','EimeDeploy.exe','Eimex64.dll','Eimex86.dll','rime.dll',
              'LICENSE.txt']:
        shutil.copyfile(APP/f,payload/f)
    assert digest(payload/'rime.dll')=='2d8f1bc3737635a11d9fb1bfca4dc9e70533633930a8a0142a81ca879c39c45b'
    for d in ['defaults','licenses','examples','Pictures']:
        shutil.copytree(ROOT/d,payload/d)
    shared_data(payload/'data')
    assert len(list(payload.rglob('stroke.dict.yaml')))==1
    assert not list(payload.rglob('stroke.*.bin'))
    for name in ['README.md','TECHNICAL.md','NOTICE.md','HANDOVER.md']:
        if (ROOT/name).exists():shutil.copyfile(ROOT/name,payload/name)
    shutil.copyfile(ROOT/'LICENSE',payload/'LICENSE')
    banned=re.compile(r'(\.userdb|\.token|\.chart-token|keylog|input_count|\.pdb|\.tmp|\.counts|\.times|settings\.json|[\\/]preview)',re.I)
    paths=sorted(p.relative_to(payload) for p in payload.rglob('*') if p.is_file())
    assert all(not banned.search(str(p)) for p in paths)
    assert not list((payload/'Pictures').glob('*fail*.png'))
    assert not list((payload/'Pictures').glob('test-*.png'))
    assert all(p.suffix.lower() not in {'.pinyin','.counts','.times','.ldb','.dpapi','.gz','.zip'} for p in paths)
    for binary in payload.glob('Eime*'):
        blob=binary.read_bytes().lower()
        for encoding in ('utf-8','utf-16le'):
            assert str(ROOT).lower().encode(encoding) not in blob, 'Build path in '+binary.name
    dirs=sorted([d.relative_to(payload) for d in payload.rglob('*') if d.is_dir()],key=lambda p:len(p.parts),reverse=True)
    # Remove only known files. Custom content must survive upgrades.
    legacy=[Path(x) for x in (ROOT/'installer/legacy-files.txt').read_text().splitlines()]
    assert all(not x.is_absolute() and '..' not in x.parts for x in legacy)
    with (OUT/'previous.nsh').open('w',encoding='utf-8-sig') as f:
        for v in ['1.0.0','1.0.1','1.1.0','1.2.0','1.2.1','1.2.2','1.3.0','1.3.1','1.3.2','1.3.3','1.3.4']:
            assert v!=VERSION
            prefix='${ROOT}\\v'+v
            print(f'  IfFileExists "{prefix}\\EimeServer.exe" 0 end_{v.replace(".","_")}',file=f)
            for p in paths+legacy:print(f'  Delete /REBOOTOK "{prefix}\\{p}"',file=f)
            for p in dirs+[Path("ui")]:print(f'  RMDir /REBOOTOK "{prefix}\\{p}"',file=f)
            print(f'  RMDir /REBOOTOK "{prefix}"',file=f)
            print(f'end_{v.replace(".","_")}:',file=f)
    with (OUT/'remove.nsh').open('w',encoding='utf-8-sig') as f:
        for v in [VERSION]:
            prefix='${ROOT}\\v'+v
            for p in paths:print(f'  Delete /REBOOTOK "{prefix}\\{p}"',file=f)
            for p in dirs:print(f'  RMDir /REBOOTOK "{prefix}\\{p}"',file=f)
            print(f'  RMDir /REBOOTOK "{prefix}"',file=f)
    run([TOOLS/'nsis/Bin/makensis.exe','/V3','/INPUTCHARSET','UTF8','/DVERSION='+VERSION,'/DEIME_PUBLISHER='+PUBLISHER,'installer/EIME.nsi'])
    exe=DIST/f'EIME-{VERSION}-Windows-x64-Setup.exe'
    dest=OUT/('extract-'+uuid.uuid4().hex[:8])
    subprocess.run([TOOLS/'reference/7z.exe','x',exe,'-o'+str(dest),'-y'],check=True,stdout=subprocess.DEVNULL)
    assert digest(next(dest.rglob('EimeLocation.exe')))==digest(OUT/'EimeLocation.exe')
    extracted=next(dest.rglob('EIME.exe')).parent
    helper=next(dest.rglob('PrepareUpgrade.exe'))
    assert digest(helper)==digest(payload/"EIME.exe")
    for name in ("EimeDeploy.exe","rime.dll"):
        assert digest(helper.parent/name)==digest(payload/name)
    for p in paths:
        assert digest(extracted/p)==digest(payload/p),p
    run([sys.executable,'tests/metadata.py','--extracted',extracted,exe,next(dest.rglob('EimeLocation.exe'))])
    print('Checked files:',len(paths),'at',extracted)
    print('SHA-256:',digest(exe))
    (DIST/(exe.name+'.sha256')).write_text(digest(exe)+'  '+exe.name+'\n',encoding='ascii')
    (OUT/'verified.txt').write_text(str(extracted),encoding='utf-8')
if __name__=='__main__':package()
