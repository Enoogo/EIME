#include "stdafx.h"
#include "Register.h"
#include <strsafe.h>
#include <WeaselUtility.h>

#define CLSID_STRLEN 38  // strlen("{xxxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxx}")

static const char c_szInfoKeyPrefix[] = "CLSID\\";
static const char c_szTipKeyPrefix[] = "Software\\Microsft\\CTF\\TIP\\";
static const char c_szInProcSvr32[] = "InprocServer32";
static const char c_szModelName[] = "ThreadingModel";

BOOL RegisterProfiles() {
#define CHECK_HR(hr) \
  if (FAILED(hr))    \
  return FALSE

  CComPtr<ITfInputProcessorProfileMgr> pInputProcessorProfileMgr;
  CHECK_HR(pInputProcessorProfileMgr.CoCreateInstance(
      CLSID_TF_InputProcessorProfiles, NULL, CLSCTX_ALL));
  const auto text_service_desc = get_weasel_ime_name();
  const WCHAR* text_service_desc_str = text_service_desc.c_str();
  ULONG text_service_desc_len = static_cast<ULONG>(text_service_desc.size());

  WCHAR achIconFile[MAX_PATH];
  ULONG cchIconFile =
      GetModuleFileNameW(g_hInst, achIconFile, ARRAYSIZE(achIconFile));

  const auto register_profile = [&](LANGID langId, HKL hkl, BOOL enable) {
    return pInputProcessorProfileMgr->RegisterProfile(
        c_clsidTextService, langId, c_guidProfile, text_service_desc_str,
        text_service_desc_len, achIconFile, cchIconFile, TEXTSERVICE_ICON_INDEX,
        hkl, 0, enable, 0);
  };

  CHECK_HR(register_profile(TEXTSERVICE_LANGID_HANS, NULL, TRUE));
#undef CHECK_HR

  return TRUE;
}

void UnregisterProfiles() {
  CComPtr<ITfInputProcessorProfileMgr> pInputProcessorProfileMgr;
  if (FAILED(pInputProcessorProfileMgr.CoCreateInstance(
          CLSID_TF_InputProcessorProfiles, NULL, CLSCTX_ALL)))
    return;
  const auto unregister_profile = [&](LANGID id) {
    pInputProcessorProfileMgr->UnregisterProfile(c_clsidTextService, id,
                                                 c_guidProfile, 0);
  };
  unregister_profile(TEXTSERVICE_LANGID_HANS);
}

const GUID SupportCategories0[] = {
    GUID_TFCAT_CATEGORY_OF_TIP, GUID_TFCAT_TIP_KEYBOARD,
    // GUID_TFCAT_TIP_SPEECH,
    // GUID_TFCAT_TIP_HANDWRITING,
    GUID_TFCAT_TIPCAP_UIELEMENTENABLED,
    GUID_TFCAT_TIPCAP_INPUTMODECOMPARTMENT, GUID_TFCAT_TIPCAP_COMLESS,
    GUID_TFCAT_TIPCAP_WOW16, GUID_TFCAT_TIPCAP_IMMERSIVESUPPORT,
    GUID_TFCAT_TIPCAP_SYSTRAYSUPPORT, GUID_TFCAT_PROP_AUDIODATA,
    GUID_TFCAT_PROP_INKDATA, GUID_TFCAT_PROPSTYLE_CUSTOM,
    GUID_TFCAT_PROPSTYLE_STATIC, GUID_TFCAT_PROPSTYLE_STATICCOMPACT,
    GUID_TFCAT_DISPLAYATTRIBUTEPROVIDER, GUID_TFCAT_DISPLAYATTRIBUTEPROPERTY};

BOOL RegisterCategories() {
  CComPtr<ITfCategoryMgr> pCategoryMgr = NULL;
  if (FAILED(CoCreateInstance(CLSID_TF_CategoryMgr, NULL, CLSCTX_INPROC_SERVER,
                              IID_ITfCategoryMgr, (LPVOID*)&pCategoryMgr)))
    return FALSE;
  for (const auto& guid : SupportCategories0) {
    if (FAILED(pCategoryMgr->RegisterCategory(c_clsidTextService, guid,
                                              c_clsidTextService)))
      return FALSE;
  }
  return TRUE;
}

void UnregisterCategories() {
  CComPtr<ITfCategoryMgr> pCategoryMgr = NULL;
  if (FAILED(CoCreateInstance(CLSID_TF_CategoryMgr, NULL, CLSCTX_INPROC_SERVER,
                              IID_ITfCategoryMgr, (LPVOID*)&pCategoryMgr)))
    return;
  for (const auto& guid : SupportCategories0)
    pCategoryMgr->UnregisterCategory(c_clsidTextService, guid,
                                     c_clsidTextService);
}


static std::wstring serviceKey() {
  wchar_t id[40]{};
  StringFromGUID2(c_clsidTextService,id,40);
  return std::wstring(L"SOFTWARE\\Classes\\CLSID\\")+id;
}
BOOL RegisterServer() {
  auto key=serviceKey();
  wchar_t path[MAX_PATH]{};
  auto n=GetModuleFileNameW(g_hInst,path,MAX_PATH);
  if (!n || n>=MAX_PATH) return FALSE;
  auto put=[](const std::wstring& k, LPCWSTR name, LPCWSTR text) {
    return RegSetKeyValueW(HKEY_LOCAL_MACHINE,k.c_str(),name,REG_SZ,text,
                           DWORD((wcslen(text)+1)*sizeof(wchar_t)))==ERROR_SUCCESS;
  };
  auto inproc=key+L"\\InprocServer32";
  return put(key,nullptr,L"EIME") && put(inproc,nullptr,path) &&
         put(inproc,L"ThreadingModel",L"Apartment");
}
void UnregisterServer() {
  RegDeleteTreeW(HKEY_LOCAL_MACHINE,serviceKey().c_str());
}
