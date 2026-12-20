"""Explicit maintainer commands. Only publishes to Enoogo/EIME, never replaces a published asset."""
import json,hashlib,sys,subprocess,os,re,urllib.request,urllib.error,urllib.parse,time
from pathlib import Path
from native import ROOT,VERSION
SLUG="Enoogo/EIME"
API="https://api.github.com/repos/"+SLUG
TAG='v'+VERSION
SETUP=ROOT/'dist'/('EIME-'+VERSION+'-Windows-x64-Setup.exe')
def api(path,method='GET',body=None):
    env=dict(os.environ,GIT_TERMINAL_PROMPT='0',GCM_INTERACTIVE='never')
    credential=subprocess.check_output(['git','credential','fill'],input=b'protocol=https\nhost=github.com\nusername=Enoogo\n\n',env=env)
    auth=dict(line.split('=',1) for line in credential.decode().splitlines() if '=' in line)
    headers={'Authorization':'Bearer '+auth['password'],'Accept':'application/vnd.github+json','User-Agent':'EIME-release'}
    url=API+path
    if isinstance(body,Path):
        url='https://uploads.github.com/repos/'+SLUG+path
        headers['Content-Type']='application/octet-stream'
        body=body.read_bytes()
    elif body is not None:
        headers['Content-Type']='application/json'
        body=json.dumps(body).encode()
    req=urllib.request.Request(url,headers=headers,method=method,data=body)
    try:
        with urllib.request.urlopen(req,timeout=120) as res:return json.loads(res.read() or b'{}')
    except urllib.error.HTTPError as e:
        raise SystemExit(str(e.code)+' '+e.read().decode()[:500])
def checksum():return hashlib.sha256(SETUP.read_bytes()).hexdigest()
def publish():
    assert re.fullmatch(r'v\d+\.\d+\.\d+',TAG)
    sha=subprocess.check_output(['git','rev-parse',TAG+'^{commit}'],cwd=ROOT).decode().strip()
    assert sha==subprocess.check_output(['git','rev-parse','HEAD'],cwd=ROOT).decode().strip()
    expected=checksum()
    sums=SETUP.with_suffix('.exe.sha256')
    assert sums.read_text().split()[0]==expected
    notes=(ROOT/'releases'/(TAG+'.md')).read_text(encoding='utf-8').strip()
    rel=next((r for r in api('/releases') if r['tag_name']==TAG),None)
    if rel and not rel['draft']:raise SystemExit('Release already published')
    if not rel:
        rel=api('/releases','POST',dict(tag_name=TAG,target_commitish=sha,name='EIME '+VERSION+' · Enoogo IME',draft=True,prerelease=True,body=notes+'\n\nSHA-256  `'+expected+'`'))
    path='/releases/'+str(rel['id'])
    for f in [SETUP,sums]:
        asset=next((a for a in rel['assets'] if a['name']==f.name),None)
        if not asset:
            asset=api(path+'/assets?name='+urllib.parse.quote(f.name),'POST',f)
        assert asset['size']==f.stat().st_size
        if asset.get('digest'):assert asset['digest']=='sha256:'+hashlib.sha256(f.read_bytes()).hexdigest()
        print('Uploaded and verified',f.name)
    print(api(path,'PATCH',dict(draft=False,prerelease=True))['html_url'])
def verify():
    release=api('/releases/tags/'+TAG)
    exe=next(asset for asset in release['assets'] if asset['name']==SETUP.name)
    assert exe.get('digest')=='sha256:'+checksum()
    print('Public release',release['html_url'],exe['size'],exe['digest'],'prerelease',release['prerelease'])
    return release
def status():
    runs=api('/actions/workflows/windows.yml/runs?per_page=6')['workflow_runs']
    for r in runs:
        print(r['id'],r['head_sha'][:10],r['status'],r['conclusion'],r['html_url'])
    if runs:
        for job in api('/actions/runs/'+str(runs[0]['id'])+'/jobs')['jobs']:
            for s in job['steps']:print(s['name'],s['status'],s['conclusion'])
        if not any(job['steps'] for job in api('/actions/runs/'+str(runs[0]['id'])+'/jobs')['jobs']):return runs
        for ann in api('/check-runs/'+str(job['id'])+'/annotations'):
            print(ann['message'][:1200])
    return runs
if __name__=='__main__':
    command=sys.argv[1]
    if command=='publish':publish()
    elif command=='dispatch':
        verify()
        print(api('/actions/workflows/windows.yml/dispatches','POST',dict(ref='main',inputs={'tag':TAG,'sha256':checksum()})))
    elif command=='status':status()
    elif command=='verify':verify()
    elif command=='stable':
        rel=verify()
        latest=status()[0]
        assert latest['conclusion']=='success'
        assert latest['head_sha']==subprocess.check_output(['git','rev-parse','HEAD']).decode().strip()
        print(api('/releases/'+str(rel['id']),'PATCH',dict(prerelease=False,make_latest='true'))['html_url'])
    else:raise SystemExit('Use publish, dispatch, status, stable or verify')
