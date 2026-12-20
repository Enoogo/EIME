import sys,subprocess,shutil
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'build'))
from native import OUT,APP,setup,run

def verify(app=APP):
    import ctypes
    dll=ctypes.WinDLL('user32',use_last_error=True)
    kernel=ctypes.WinDLL('kernel32',use_last_error=True)
    kernel.LoadLibraryExW.restype=ctypes.c_void_p
    dll.LoadMenuW.restype=ctypes.c_void_p
    dll.GetSubMenu.restype=ctypes.c_void_p
    ptr=ctypes.c_void_p
    for filename,menus in [('EimeServer.exe',[105]),('Eimex86.dll',[105,108,109]),('Eimex64.dll',[105,108,109])]:
        handle=ptr(kernel.LoadLibraryExW(str(app/filename),None,2))
        assert handle.value
        for resource in menus:
            menu=ptr(dll.LoadMenuW(handle,ptr(resource)))
            assert menu.value,(filename,resource)
            popup=ptr(dll.GetSubMenu(menu,0))
            ids=[dll.GetMenuItemID(popup,i) for i in range(dll.GetMenuItemCount(popup))]
            assert ids[:7]==[40008,40010,40017,40019,40018,40020,40021],(filename,resource,ids)
            dll.DestroyMenu(menu)
        kernel.FreeLibrary(handle)
    print('Tray and language bar resources OK')
    for arch in ['x86','x64']:
        env=setup(arch)
        work=OUT/arch
        dest=work/'comprobe.exe'
        cmd=[shutil.which('cl',path=env['PATH']),'/nologo','/O2','/MT','/EHsc','/std:c++17',
             '/utf-8','/DUNICODE','/D_UNICODE','/DNDEBUG',ROOT/'tests/ComProbe.cpp',
             '/Fe:'+str(dest),'/link','ole32.lib','uuid.lib','user32.lib']
        run(cmd,work,env)
        run([dest,app/('Eime'+arch+'.dll')],work,env)
if __name__=='__main__':verify(Path(sys.argv[1]).resolve() if len(sys.argv)>1 else APP)
