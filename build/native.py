"""Build the EIME Text Services Framework components without running an upstream installer."""
from pathlib import Path
import os, shutil, subprocess, sys, hashlib

ROOT=Path(__file__).resolve().parents[1]
TOOLS=ROOT/'tools'
SRC=ROOT/'native'
OUT=ROOT/'out'
APP=OUT/'app'
BOOST=TOOLS/'boost_1_84_0'
VERSION=(ROOT/'VERSION').read_text().strip()
VERSION_DEFS=['VERSION_'+k+'='+v for k,v in zip(['MAJOR','MINOR','PATCH'],VERSION.split('.'))]

def run(cmd,cwd=ROOT,env=None):
    print('>',Path(cmd[0]).name,cmd[-1],flush=True)
    subprocess.run(list(map(str,cmd)),cwd=cwd,env=env,check=True)

def directories(*dirs):
    return ';'.join(map(str,dirs))

def setup(arch):
    vc=next((TOOLS/'vs/Contents/VC/Tools/MSVC').iterdir())
    sdk=TOOLS/'sdk/c'
    sdkver='10.0.26100.0'
    lib=TOOLS/('sdk.'+arch)/'c'
    inc=sdk/'Include'/sdkver
    env=os.environ.copy()
    env['PATH']=directories(vc/'bin/Hostx64'/arch,vc/'bin/Hostx64/x64',sdk/'bin'/sdkver/'x64',env['PATH'])
    env['INCLUDE']=directories(SRC/'include',SRC,BOOST,vc/'include',vc/'atlmfc/include',
                               inc/'ucrt',inc/'shared',inc/'um',inc/'winrt',inc/'cppwinrt')
    env['LIB']=directories(vc/'lib'/arch,vc/'atlmfc/lib'/arch,lib/'um'/arch,lib/'ucrt'/arch)
    return env

def arch_build(arch,stage):
    work=OUT/arch
    work.mkdir(parents=True,exist_ok=True)
    env=setup(arch)
    # Always use the compiler and linker from the selected portable toolchain.
    def exec_tool(cmd,cwd=work):
        name=shutil.which(cmd[0],path=env['PATH'])
        if not name: raise FileNotFoundError(cmd[0])
        local=env.copy()
        if cmd[0]=='cl':
            local['INCLUDE']=directories(*(os.path.relpath(x,cwd) for x in env['INCLUDE'].split(';')))
        run([name,*cmd[1:]],cwd,local)
    defs=['UNICODE','_UNICODE','WIN32','_WINDOWS','NDEBUG','STRICT','_CRT_SECURE_NO_WARNINGS',
          'BOOST_ALL_NO_LIB','BOOST_THREAD_USE_LIB','BOOST_USE_WINAPI_VERSION=0x0603',*VERSION_DEFS]
    def compile_files(name,files,extra=[],headers=[]):
        objdir=work/name
        objdir.mkdir(exist_ok=True)
        files=list(files)
        targets=[objdir/(p.stem+'.obj') for p in files]
        stamp=max([Path(__file__).stat().st_mtime,(ROOT/'VERSION').stat().st_mtime]+[p.stat().st_mtime for p in headers])
        todo=[p for p,o in zip(files,targets) if not o.exists() or o.stat().st_mtime<max(stamp,p.stat().st_mtime)]
        if todo:
            exec_tool(['cl','/nologo','/c','/O2','/MT','/Gy','/Gw','/EHsc','/std:c++17','/utf-8','/MP5','/W2',
                       '/bigobj','/Zc:__cplusplus',*['/D'+d for d in defs+extra],*[os.path.relpath(src,objdir) for src in todo]],objdir)
        return targets
    boostlib=work/'boost.lib'
    if not boostlib.exists() or stage=='boost' or boostlib.stat().st_mtime<Path(__file__).stat().st_mtime:
        ser=BOOST/'libs/serialization/src'
        thr=BOOST/'libs/thread/src'
        sources=[s for s in ser.glob('*.cpp') if not any(t in s.name for t in ['binary','xml','polymorphic','stl_port'])]
        objs=compile_files('boost',sources)
        objs+=compile_files('thread',[thr/f for f in ('win32/thread.cpp','win32/tss_pe.cpp','win32/tss_dll.cpp','future.cpp')],['BOOST_THREAD_BUILD_LIB'])
        exec_tool(['lib','/nologo','/OUT:'+str(boostlib),*objs])
    if stage=='boost':return
    headers=list(SRC.rglob('*.h'))+list(SRC.rglob('*.hpp'))
    def group(name,extra=[]):
        files=[p for p in (SRC/name).glob('*.cpp') if p.name not in ('stdafx.cpp','WeaselService.cpp')]
        return compile_files(name,files,extra,headers)
    def resource(name):
        from branding import resource_definitions
        directory=SRC if name=='Deploy' else SRC/name
        res=work/(name+'.res')
        macros=VERSION_DEFS+['PRODUCT_VERSION='+VERSION,'FILE_VERSION="'+VERSION+'.0"','UNICODE','_UNICODE']
        macros+=resource_definitions()
        if arch=='x64':macros+=['WIN64']
        exec_tool(['rc','/nologo','/c65001',*['/d'+d for d in macros],'/fo'+str(res),name+'.rc'],directory)
        return res
    def link(file,inputs,flags):
        if file.endswith('.exe'):
            flags=[*flags,'/MANIFESTINPUT:'+str(SRC/'utf8.manifest')]
        exec_tool(['link','/nologo','/OPT:REF','/OPT:ICF','/DYNAMICBASE','/NXCOMPAT','/MANIFEST:EMBED',
                  '/OUT:'+str(APP/file),*inputs,boostlib,*flags,
                  *[x+'.lib' for x in 'advapi32 comdlg32 comctl32 user32 kernel32 gdi32 shell32 ole32 oleaut32 uuid imm32 usp10 shlwapi version shcore gdiplus d2d1 dwrite dwmapi windowscodecs uxtheme'.split()]])
    ipc=group('WeaselIPC',['_LIB'])
    if stage!='deploy':
        ui=group('WeaselUI',['_LIB'])
        tsf=group('WeaselTSF',['_USRDLL','WEASELTSF_EXPORTS'])
        link('Eime'+arch+'.dll',tsf+ipc+ui+[resource('WeaselTSF')],['/DLL','/DEF:'+str(SRC/'WeaselTSF/WeaselTSF.def'),'/IMPLIB:'+str(work/'tsf.lib')])
    if arch=='x64':
        importlib=work/'rime.lib'
        (work/'rime.def').write_text('LIBRARY rime.dll\nEXPORTS\n  rime_get_api\n')
        exec_tool(['lib','/nologo','/def:rime.def','/machine:x64','/out:'+str(importlib)])
        if stage!='tsf':
            deploy=compile_files('deploy',[SRC/'Deploy.cpp'],headers=headers)
            link('EimeDeploy.exe',deploy+ipc+[importlib,resource('Deploy')],['/SUBSYSTEM:WINDOWS'])
        if stage not in ('deploy','tsf'):
            server=group('WeaselServer')+group('WeaselIPCServer',['_LIB'])+group('RimeWithWeasel',['_LIB'])
            link('EimeServer.exe',server+ipc+ui+[resource('WeaselServer'),importlib],['/SUBSYSTEM:WINDOWS'])

def main(stage='all'):
    APP.mkdir(exist_ok=True,parents=True)
    arch_build('x64',stage)
    if stage not in ('deploy','server'):arch_build('x86',stage)

if __name__=='__main__':main(*(sys.argv[1:]))
