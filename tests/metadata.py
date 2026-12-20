"""Check every localized string table in shipped EIME files, not third-party DLLs."""
import sys
from pathlib import Path
import pefile
ROOT=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(ROOT/'build'))
from native import APP, OUT, VERSION
from branding import PUBLISHER
NATIVE=('EimeServer.exe','EimeDeploy.exe','Eimex64.dll','Eimex86.dll')
NATIVE_TARGETS={name.casefold() for name in NATIVE}

def check(path):
    versions=set()
    assert PUBLISHER=="Enoogo","Unexpected EIME publisher"
    with pefile.PE(str(path)) as binary:
        tables=[t for group in getattr(binary,'FileInfo',[]) for section in group
                for t in getattr(section,'StringTable',[])]
        assert tables, f'Missing version resource in {path.name}'
        for table in tables:
            lang=table.LangID.decode().lower()
            versions.add(lang)
            data={key.decode():value.decode() for key,value in table.entries.items()}
            assert data.get('CompanyName')==PUBLISHER,(path.name,lang,data.get('CompanyName'))
            assert data.get('FileDescription','').startswith('EIME'),(path.name,lang,'description')
            assert data.get('ProductVersion') in [VERSION,VERSION+'.0'],(path.name,lang,data.get('ProductVersion'))
            if path.name.casefold() in NATIVE_TARGETS:
                assert data['OriginalFilename'].lower()==path.name.lower(),(path.name,data['OriginalFilename'])
                assert 'Enoogo' in data['LegalCopyright']
        if path.name.casefold() in NATIVE_TARGETS:
            assert versions=={'080404b0','040404b0','040904b0'},(path.name,versions)
    print('Verified publisher',PUBLISHER,path.name,','.join(sorted(versions)))

def verify(folder,setup,helper):
    for name in [*NATIVE,'EIME.exe']:
        check(folder/name)
    check(helper)
    check(setup)

if __name__=='__main__':
    if sys.argv[1:2]==['--extracted']:
        verify(*(Path(value) for value in sys.argv[2:]))
    elif len(sys.argv)>1:
        for path in sys.argv[1:]:check(Path(path))
    else:
        verify(APP,ROOT/'dist'/f'EIME-{VERSION}-Windows-x64-Setup.exe',OUT/'EimeLocation.exe')
