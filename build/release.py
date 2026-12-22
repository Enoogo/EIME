"""Build one version, run integration checks and verify the extracted payload."""
from pathlib import Path
import sys,shutil,subprocess,os
from native import ROOT,TOOLS,APP,OUT,main,run
from desktop import desktop
from package import package

def build():
    import pefile  # check the metadata test dependency before compiling
    os.chdir(ROOT)
    if not (TOOLS/'rimedll/rime.dll').exists():raise SystemExit('Run python build/bootstrap.py first.')
    APP.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(TOOLS/'rimedll/rime.dll',APP/'rime.dll')
    shutil.copytree(TOOLS/'reference/data',APP/'data',dirs_exist_ok=True,ignore=shutil.ignore_patterns('preview'))
    desktop()
    main()
    run([sys.executable,'tests/wizard.py'])
    run([sys.executable,'tests/menus.py'])
    run([sys.executable,'tests/regression.py'])
    run([sys.executable,'tests/interaction.py'])
    run([sys.executable,'tests/preview.py'])
    run([sys.executable,'tests/stroke_preview.py'])
    package()
    exe=Path((OUT/'verified.txt').read_text(encoding='utf-8'))
    run([sys.executable,'tests/unicode_path.py',exe])
    run([sys.executable,'tests/com.py',exe])
    run([sys.executable,'tests/engine.py',exe])
    print('EIME release tests passed.')
if __name__=='__main__':build()
