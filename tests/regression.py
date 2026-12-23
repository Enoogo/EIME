"""Counter lifecycle tests in an isolated profile for a clean Windows session."""
from pathlib import Path
import os,sys,uuid,time,subprocess,shutil
from engine import APP,OUT,probe,run

def main():
    from engine import isolated
    isolated(APP)
    folder=OUT/('regression-'+uuid.uuid4().hex[:8])
    folder.mkdir()
    env=dict(os.environ,APPDATA=str(folder),TEMP=str(folder),TMP=str(folder))
    p=probe('x64')
    run([APP/'EimeDeploy.exe','/quiet'],folder,env)
    user=folder/'EIME'
    (user/'settings.yaml').write_text('keylog_timestamp: false\n',encoding='utf-8')
    server=subprocess.Popen([APP/'EimeServer.exe'],cwd=folder,env=env,creationflags=subprocess.CREATE_NO_WINDOW)
    def query(mode):
        subprocess.run([p,mode],cwd=folder,env=env,check=True,timeout=40)
    try:
        query('standard')
        run([APP/'EimeDeploy.exe','/quiet'],folder,env)
        stats=user/'stats'
        daily=list(stats.glob('*.counts'))
        assert len(daily)==1 and not list(stats.glob('*.times'))
        assert sum(int(l.split()[1]) for l in daily[0].read_text().splitlines())==2
        assert not list(stats.glob('*.pinyin'))
        original=daily[0].read_bytes()
        (user/'counting.txt').write_text('off',encoding='utf-8')
        run([APP/'EimeDeploy.exe','/quiet'],folder,env)
        query('disabled')
        query("digit-off")
        schema=user/"luna_pinyin_simp.custom.yaml"
        source=schema.read_text(encoding='utf8')
        assert 'stroke_tab' not in source
        # Preserve 1.3.3/1.3.4 patches on upgrade. Neither legacy setting
        # may capture Tab or prevent backtick from working.
        for old in ('true','false'):
            patch=source+"\n  eime/digit: true\n  eime/stroke_tab: "+old+"\n"
            schema.write_text(patch,encoding='utf8')
            run([APP/'EimeDeploy.exe','/quiet'],folder,env)
            assert schema.read_text(encoding='utf8')==patch
            query("digit-on")
            if old=='true':
                query("filter")
                query("strokes")
            query("no-tab")
        schema.write_text(source,encoding='utf8')
        weasel=user/'weasel.custom.yaml'
        original_style=weasel.read_text(encoding='utf8')
        weasel.write_text(original_style+"\n  app_options/probe.exe/ascii_mode: true\n",encoding='utf8')
        run([APP/'EimeDeploy.exe','/quiet'],folder,env)
        query("ascii")
        weasel.write_text(original_style,encoding='utf8')
        time.sleep(2.4)
        assert daily[0].read_bytes()==original
        (user/'counting.txt').write_text('on',encoding='utf-8')
        (user/'composition-review.txt').write_text('enabled',encoding='utf-8')
        run([APP/'EimeDeploy.exe','/quiet'],folder,env)
        query('review')
        assert server.poll() is None
        print('Live deployment and disabling counters preserved all previous data')
    finally:
        if server.poll() is None:
            run([APP/'EimeServer.exe','/q'],folder,env)
            assert server.wait(timeout=15)==0
    assert sum(int(l.split()[1]) for l in daily[0].read_text().splitlines())==8
    assert not list(stats.glob('*.times'))
    review=next(stats.glob('*.pinyin'))
    assert b'nihao' not in review.read_bytes() and b'ceshi' not in review.read_bytes()
    (OUT/'review-sample.txt').write_text(str(review),encoding='utf8')
    print('Re-enabled, flushed on shutdown, no timestamps')
if __name__=='__main__':main()
