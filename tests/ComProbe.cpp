#include <windows.h>
#include <msctf.h>
#include <cstdio>
#include <string>
#include <objbase.h>

// Instantiate the COM factory directly. No registry writes or simulated input.
int wmain(int argc,wchar_t** argv) {
  if(argc!=2 || FAILED(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED)))return 2;
  HMODULE module=LoadLibraryExW(argv[1],nullptr,LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32);
  if(!module)return 3;
  using Factory=HRESULT (STDAPICALLTYPE*)(REFCLSID,REFIID,LPVOID*);
  auto make=reinterpret_cast<Factory>(GetProcAddress(module,"DllGetClassObject"));
  if(!make||!GetProcAddress(module,"DllRegisterServer")||!GetProcAddress(module,"DllUnregisterServer"))return 4;
  CLSID clsid;
  CLSIDFromString(L"{A218723A-736B-5B8A-8092-596A43CC2DDE}",&clsid);
  IClassFactory* cf=nullptr;
  if(FAILED(make(clsid,IID_IClassFactory,(void**)&cf)))return 5;
  ITfTextInputProcessorEx* tip=nullptr;
  if(FAILED(cf->CreateInstance(nullptr,IID_ITfTextInputProcessorEx,(void**)&tip)))return 6;
  ITfKeyEventSink* sink=nullptr;
  if(FAILED(tip->QueryInterface(IID_ITfKeyEventSink,(void**)&sink)))return 7;
  sink->Release();
  tip->Release();
  cf->Release();
  FreeLibrary(module);
  CoUninitialize();
  printf("Verified %u-bit TSF factory, input processor, key-event interface and registration exports\n",unsigned(sizeof(void*)*8));
  return 0;
}
