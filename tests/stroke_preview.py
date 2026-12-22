"""Render a real candidate menu from a fresh profile into documentation images."""
from engine import ROOT, APP, OUT, setup, run, isolated
import os, shutil, subprocess, uuid

def test():
    isolated(APP)
    work=OUT/'x64'
    env=setup('x64')
    folder=OUT/('stroke-preview-'+uuid.uuid4().hex[:8])
    folder.mkdir()
    env.update(APPDATA=str(folder),TEMP=str(folder),TMP=str(folder))
    objects=list((work/'WeaselIPC').glob('*.obj'))
    objects+=[p for p in (work/'WeaselUI').glob('*.obj') if p.stem!='WeaselPanel']
    exe=folder/'StrokePreview.exe'
    libs='advapi32 comdlg32 comctl32 user32 kernel32 gdi32 shell32 ole32 oleaut32 uuid imm32 usp10 shlwapi version shcore gdiplus d2d1 dwrite dwmapi windowscodecs uxtheme'
    run([shutil.which('cl',path=env['PATH']),'/nologo','/O2','/MT','/EHsc','/std:c++17',
         '/utf-8','/DUNICODE','/D_UNICODE','/DBOOST_ALL_NO_LIB','/DNDEBUG','/DEIME_PANEL_PREVIEW',
         ROOT/'tests/StrokePreview.cpp',ROOT/'native/WeaselUI/WeaselPanel.cpp',
         *objects,work/'boost.lib','/Fe:'+str(exe),'/link',*[lib+'.lib' for lib in libs.split()]],folder,env)
    run([APP/'EimeDeploy.exe','/quiet'],folder,env)
    proc=subprocess.Popen([APP/'EimeServer.exe'],cwd=folder,env=env,creationflags=subprocess.CREATE_NO_WINDOW)
    try:
        subprocess.run([exe],cwd=folder,env=env,timeout=35,check=True)
        for name in ['pinyin-yi','pinyin-filter','pinyin-y']:
            image=folder/(name+'.png')
            assert image.stat().st_size>400
            shutil.copyfile(image,ROOT/'Pictures'/image.name)
    finally:
        if proc.poll() is None:
            run([APP/'EimeServer.exe','/q'],folder,env)
            proc.wait(timeout=15)

if __name__=='__main__': test()
