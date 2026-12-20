#include <windows.h>
#include <shellapi.h>
#include <fstream>
#include <filesystem>
#include <string>
#include <WeaselIPC.h>
#include <WeaselConstants.h>
#include <rime_api.h>

namespace {
struct Maintenance {
  HANDLE lock;
  weasel::Client client;
  bool connected = false;
  Maintenance() {
    lock = CreateMutexW(nullptr, FALSE, (L"EimeDeployMutex"+EimeInstanceSuffix()).c_str());
    if (!lock || GetLastError()==ERROR_ALREADY_EXISTS) {
      if (lock) CloseHandle(lock);
      lock=nullptr;
      return;
    }
    connected=client.Connect();
    if (connected) client.StartMaintenance();
  }
  ~Maintenance() {
    if (lock) CloseHandle(lock);
    if (connected) client.EndMaintenance();
  }
};

int deploy(const std::wstring& command) {
  wchar_t exe[MAX_PATH]{}, base[MAX_PATH]{};
  GetModuleFileNameW(nullptr,exe,MAX_PATH);
  if (!GetEnvironmentVariableW(L"APPDATA",base,MAX_PATH)) return 3;
  const auto root=fs::path(exe).parent_path();
  const auto user=fs::path(base)/"EIME";
  const auto defaults=root/"defaults";
  Maintenance maintenance;
  if (!maintenance.lock) return 4;
  // A synchronous maintenance lease flushes Rime and the counter writer.
  // The parent owns the pipe. EOF also releases the lease after a crash.
  if (command == L"/snapshot") {
    DWORD n = 0;
    if (!WriteFile(GetStdHandle(STD_OUTPUT_HANDLE), "ready\n", 6, &n, nullptr)) return 6;
    char c = 0;
    ReadFile(GetStdHandle(STD_INPUT_HANDLE), &c, 1, &n, nullptr);
    if (c != 'D') return 0;
  }
  fs::create_directories(user);
  // Distribute defaults once. Never replace a user's scheme, Lua or dictionary.
  for (const auto& item: fs::recursive_directory_iterator(defaults)) {
    auto rel=item.path().lexically_relative(defaults);
    if (item.is_directory()) fs::create_directories(user/rel);
    else if (item.is_regular_file() && !fs::exists(user/rel))
      fs::copy_file(item.path(),user/rel,fs::copy_options::skip_existing);
  }
  auto shared=(root/"data").u8string();
  auto profile=user.u8string();
  auto log=WeaselLogPath().u8string();
  RIME_STRUCT(RimeTraits, traits);
  traits.shared_data_dir=shared.c_str();
  traits.prebuilt_data_dir=shared.c_str();
  traits.user_data_dir=profile.c_str();
  traits.distribution_name="EIME";
  traits.distribution_code_name="EIME";
  traits.distribution_version=WEASEL_VERSION;
  traits.app_name="rime.eime.deploy";
  traits.log_dir=log.c_str();
  auto api=rime_get_api();
  api->setup(&traits);
  api->deployer_initialize(nullptr);
  bool ok;
  if (command==L"/sync") {
    ok=api->sync_user_data();
    if (ok) api->join_maintenance_thread();
  } else {
    // Rime compares dependency mtimes in whole seconds. Two quick saves can
    // otherwise keep an older compiled configuration with a matching timestamp.
    // Only invalidate generated YAML in our own profile, never any user sources.
    for (auto name : {"default.yaml","weasel.yaml","luna_pinyin_simp.schema.yaml"}) {
      auto generated=user/"build"/name;
      if (fs::is_regular_file(generated)) fs::remove(generated);
    }
    ok=api->deploy();
    ok=api->deploy_config_file("weasel.yaml","config_version") && ok;
    ok=ok && fs::exists(user/"build"/"default.yaml") &&
       fs::exists(user/"build"/"weasel.yaml") &&
       fs::exists(user/"build"/"luna_pinyin_simp.schema.yaml");
  }
  api->finalize();
  return ok ? 0 : 5;
}
}
int WINAPI wWinMain(HINSTANCE,HINSTANCE,PWSTR arg,int) {
  int code=1;
  try { code=deploy(arg); } catch (...) { code=3; }
  if (code && wcscmp(arg,L"/quiet") && wcscmp(arg,L"/snapshot"))
    MessageBoxW(nullptr,code==4 ? L"已有部署任务正在运行，请稍后重试。" :
      L"部署未完成。请检查 EIME 用户文件夹和 %TEMP%\\rime.eime 中的日志。",
      L"EIME",MB_OK|MB_ICONWARNING);
  return code;
}
