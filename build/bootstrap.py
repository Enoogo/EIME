"""Portable Windows build tools. No system install, no registration or access to a live IME."""
import json,hashlib,zipfile,os,shutil,subprocess,concurrent.futures,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
TOOLS=ROOT/'tools'
LOCK=json.loads((ROOT/'build/dependencies.json').read_text(encoding='utf8'))
def sha(file):return hashlib.sha256(file.read_bytes()).hexdigest()
def get(name):
    meta=LOCK[name]
    p=TOOLS/name
    if not p.exists() or sha(p)!=meta['sha256']:
        tmp=p.with_suffix(p.suffix+'.part')
        subprocess.run(['curl.exe','-fsSL','--retry','4','--retry-all-errors','--connect-timeout','20','--max-time','900',
                        '-H','Accept: application/octet-stream',meta['url'],'-o',tmp],check=True)
        if sha(tmp)!=meta['sha256']:
            raise ValueError('Download hash mismatch for '+name+'. Verify the upstream release before changing the lock.')
        tmp.replace(p)
    print('Verified',name,flush=True)
    return p
def unpack(name):
    data=get(name)
    dest=LOCK[name].get('folder')
    if dest:
        with zipfile.ZipFile(data) as z:
            for member in z.infolist():
                if dest=='vs' and not member.filename.startswith('Contents/'):continue
                member.filename=member.filename.replace('%20',' ')
                z.extract(member,TOOLS/dest)
def bootstrap():
    TOOLS.mkdir(exist_ok=True)
    os.chdir(TOOLS)
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as executor:
        list(executor.map(get,LOCK))
    for name,v in LOCK.items():
        if v.get('folder'):unpack(name)
    seven=os.environ.get('SEVENZIP') or shutil.which('7z.exe')
    if not seven and (TOOLS/'reference/7z.exe').exists():
        seven=TOOLS/'reference/7z.exe'
    if not seven:
        raise SystemExit('Set SEVENZIP to the full path of a trusted 7z.exe (24.05 or later) before extraction.')
    def extract(file,dir,*args):
        subprocess.run([seven,'x',file,'-o'+dir,'-y',*args],check=True)
    if not (TOOLS/'reference/data/essay.txt').exists():
        extract('official.exe','reference')
    dll='2d8f1bc3737635a11d9fb1bfca4dc9e70533633930a8a0142a81ca879c39c45b'
    if not (TOOLS/'rimedll/rime.dll').is_file() or sha(TOOLS/'rimedll/rime.dll')!=dll:
        extract('official.exe','engine-choice','-aou','rime.dll')
        (TOOLS/'rimedll').mkdir(exist_ok=True)
        shutil.copyfile(next(p for p in (TOOLS/'engine-choice').glob('*.dll') if sha(p)==dll),TOOLS/'rimedll/rime.dll')
    if not (TOOLS/'boost_1_84_0/boost/version.hpp').exists():
        extract('boost.7z','.')
    if not (TOOLS/'nsis/Bin/makensis.exe').exists():
        extract('w64devkit.7z.exe','compiler','w64devkit/share/nsis/*','-r')
        shutil.copytree(TOOLS/'compiler/w64devkit/share/nsis',TOOLS/'nsis',dirs_exist_ok=True)
    if sha(TOOLS/'nsis/Bin/makensis.exe')!='830aad3ca3b64ca2730d18ef80787cc5f364c70faafd606a7a82a980010a6573':
        raise ValueError('Unexpected NSIS compiler')
    print('Ready. Run python build/release.py')
if __name__=='__main__':bootstrap()
