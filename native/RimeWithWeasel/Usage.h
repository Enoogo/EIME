#pragma once
#include <rime_api.h>
#include <filesystem>
namespace usage {
void start(const std::filesystem::path& profile);
void stop();
void before(RimeApi* api, RimeSessionId sid, int key);
void after(RimeApi* api, RimeSessionId sid);
void stroke();
void committed(RimeSessionId sid, const char* utf8);
void forget(RimeSessionId sid);
}
