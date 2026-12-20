"""Build-time identity shared by EIME's own native, managed and NSIS targets."""
from native import OUT, VERSION

PUBLISHER = 'Enoogo'
CREDIT = 'EIME © Enoogo and contributors'

def resource_definitions():
    return ['EIME_PUBLISHER="'+PUBLISHER+'"', 'EIME_CREDIT="'+CREDIT+'"']

def assembly(name, title):
    """The desktop window, location validator and personal installer use separate titles."""
    OUT.mkdir(parents=True, exist_ok=True)
    resource = OUT/(name+'.version.cs')
    attributes = {
        'AssemblyTitle': title,
        'AssemblyProduct': 'Enoogo IME',
        'AssemblyCompany': PUBLISHER,
        'AssemblyCopyright': CREDIT,
        'AssemblyVersion': VERSION+'.0',
        'AssemblyFileVersion': VERSION+'.0',
        'AssemblyInformationalVersion': VERSION,
    }
    resource.write_text(
        'using System.Reflection;\n' +
        ''.join(f'[assembly:{key}("{value}")]\n' for key,value in attributes.items()),
        encoding='utf-8-sig', newline='\n')
    return resource
