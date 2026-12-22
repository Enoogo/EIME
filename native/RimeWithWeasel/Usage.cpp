// Aggregate counters are separate from the optional, per-user protected history
// of accepted Chinese compositions. Never persist submitted text or raw input events.
#include "stdafx.h"
#include "Usage.h"
#include <condition_variable>
#include <fstream>
#include <iomanip>
#include <thread>
#include <mutex>
#include <chrono>
#include <sstream>
#include <unordered_map>
#include <memory>
#include <wincrypt.h>
#pragma comment(lib,"crypt32.lib")

namespace usage {
namespace {
using namespace std;
namespace fs = std::filesystem;
using Count = long long;
struct Totals { Count words=0, keys=0; };
struct Batch {
  Count words=0, keys=0, rollback=0;
  vector<unsigned> times;
  string selections;
};
// A fixed offset keeps existing wall-clock keys stable even across DST
// folds, time-zone changes and restarts. Never reinterpret old ledgers.
int offsetMinutes = 0;
int statisticsOffset(const fs::path& dir) {
  auto file = dir / "utc-offset.txt";
  int value;
  if (ifstream(file) >> value && value >= -840 && value <= 840) return value;
  TIME_ZONE_INFORMATION zone{};
  auto mode = GetTimeZoneInformation(&zone);
  value = -(zone.Bias + (mode == TIME_ZONE_ID_DAYLIGHT ? zone.DaylightBias : zone.StandardBias));
  ofstream(file) << value << '\n';
  return value;
}
struct Tick {
  Count slot;
  unsigned stamp;
  Tick() {
    SYSTEMTIME t;
    FILETIME ft;
    GetSystemTimeAsFileTime(&ft);
    ULARGE_INTEGER utc{};
    utc.LowPart=ft.dwLowDateTime;
    utc.HighPart=ft.dwHighDateTime;
    utc.QuadPart+=offsetMinutes*600000000LL;
    ft.dwLowDateTime=utc.LowPart;
    ft.dwHighDateTime=utc.HighPart;
    FileTimeToSystemTime(&ft,&t);
    slot=t.wYear*100000000LL+t.wMonth*1000000+t.wDay*10000+t.wHour*100+t.wMinute;
    stamp=t.wSecond*1000+t.wMilliseconds;
  }
  int day() const {return int(slot/10000);}
};
string formatted(Count v) {
  if (v<1000) return to_string(v);
  ostringstream out;
  out<<fixed<<setprecision(2)<<((v/(v<10000?10:100))/100.0)<<(v<10000?"千":"万");
  return out.str();
}
struct Session {
  size_t previous=0;
  int firstI=0;
  string selection;
};

// The detail record is the verified Rime composition of an accepted Chinese
// candidate. No English passthrough, uncommitted edits or OS key stream.
bool chineseCandidate(const char* utf8) {
  wchar_t text[256]{};
  int n=MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,utf8,-1,text,256);
  if(n<=1) return false;
  for(int j=0;j<n-1;j++)
    if(text[j]<0x3400 || text[j]>0x9fff) return false;
  return true;
}
void saveSelections(const fs::path& dest,Count slot,const string& data) {
  DATA_BLOB plain{DWORD(data.size()),(BYTE*)data.data()},protectedData{};
  if(!CryptProtectData(&plain,L"EIME composition",nullptr,nullptr,nullptr,
                       CRYPTPROTECT_UI_FORBIDDEN,&protectedData)) return;
  DWORD size=0;
  DWORD flags=CRYPT_STRING_BASE64|CRYPT_STRING_NOCRLF;
  if(CryptBinaryToStringA(protectedData.pbData,protectedData.cbData,flags,nullptr,&size)) {
    vector<char> chars(size);
    if(CryptBinaryToStringA(protectedData.pbData,protectedData.cbData,flags,chars.data(),&size))
      ofstream(dest,ios::app)<<slot<<' '<<chars.data()<<'\n';
  }
  LocalFree(protectedData.pbData);
}
struct Usage {
  fs::path path;
  map<int,Totals> daily;
  Totals total;
  unordered_map<RimeSessionId,Session> sessions;
  mutex lock;
  condition_variable wake;
  bool finishing=false;
  bool timestamps=true;
  bool review=false;
  bool enabled=true;
  map<Count,Batch> pending;
  thread writer;
  explicit Usage(const fs::path& profile): path(profile/"stats") {
    fs::create_directories(path);
    offsetMinutes=statisticsOffset(path);
    ifstream settings(profile/"settings.yaml");
    string line;
    while (getline(settings,line)) {
      if (line=="keylog_timestamp: false") timestamps=false;
    }
    ifstream consent(profile/"composition-review.txt");
    review=getline(consent,line) && line=="enabled";
    ifstream prefs(profile/"counting.txt");
    if (getline(prefs,line) && line=="off") enabled=false;
    if (!enabled) return;
    // Import snapshots contain only day totals. A refresh replaces the old snapshot.
    ifstream history(path/"history.tsv");
    int day;
    Count w,k,r,slot;
    while (history>>day>>w>>k) add(day,w,k);
    for (const auto& file:fs::directory_iterator(path)) {
      if (file.path().extension()!=".counts" || !file.is_regular_file()) continue;
      ifstream stream(file.path());
      while (getline(stream,line)) {
        istringstream row(line);
        if (row>>slot>>w>>k>>r && slot>190001010000LL && slot<300001010000LL)
          add(int(slot/10000),w,k-r);
      }
    }
    writer=thread([this]{flushLoop();});
  }
  ~Usage() {
    {lock_guard<mutex> guard(lock); finishing=true;}
    wake.notify_one();
    if (writer.joinable()) writer.join();
  }
  void add(int day, Count w, Count k) {
    auto& d=daily[day]; d.words+=w; d.keys+=k;
    total.words+=w; total.keys+=k;
  }
  void record(Tick tick, Count w, Count k, Count r=0, const string& selection={}) {
    add(tick.day(),w,k-r);
    lock_guard<mutex> guard(lock);
    auto& b=pending[tick.slot];
    b.words+=w; b.keys+=k; b.rollback+=r;
    if (!selection.empty() && b.selections.size()<16384) b.selections+=selection+'\n';
    if (k && timestamps && b.times.size()<20000) b.times.push_back(tick.stamp);
    if (pending.size()==1 && b.words==w && b.keys==k && b.rollback==r) wake.notify_one();
  }
  void flushLoop() {
    unique_lock<mutex> guard(lock);
    for (;;) {
      wake.wait(guard,[this]{return finishing || !pending.empty();});
      if (!finishing) wake.wait_for(guard,chrono::seconds(2),[this]{return finishing;});
      bool last=finishing;
      map<Count,Batch> batch;
      pending.swap(batch);
      guard.unlock();
      for (const auto& [minute,b]:batch) {
        auto month=to_string(minute/1000000);
        ofstream out(path/(month+".counts"),ios::app);
        out<<minute<<' '<<b.words<<' '<<b.keys<<' '<<b.rollback<<'\n';
        out.flush();
        if (!out) {
          lock_guard<mutex> retry(lock);
          auto& dest=pending[minute];
          dest.words+=b.words; dest.keys+=b.keys; dest.rollback+=b.rollback;
          dest.times.insert(dest.times.begin(),b.times.begin(),b.times.end());
          dest.selections.insert(0,b.selections);
          continue;
        }
        if (!b.selections.empty()) saveSelections(path/(month+".pinyin"),minute,b.selections);
        if (!b.times.empty()) {
          ofstream time(path/(month+".times"),ios::app);
          for(auto stamp:b.times)
            time<<minute<<setfill('0')<<setw(5)<<stamp<<'\n';
        }
      }
      guard.lock();
      if (last) break;
    }
  }
  void prepare(RimeApi* api,RimeSessionId sid,int key) {
    const char* raw=api->get_input(sid);
    auto& s=sessions[sid];
    s.previous=raw?strlen(raw):0;
    s.selection.clear();
    if (review && (key==' ' || (key>='0' && key<='9')) &&
        s.previous>0 && s.previous<=96 && strcmp(raw,"ii") &&
        strspn(raw,"abcdefghijklmnopqrstuvwxyz'")==s.previous &&
        !api->get_option(sid,"ascii_mode")) {
      char schema[64]{};
      if(api->get_current_schema(sid,schema,sizeof(schema)) && !strcmp(schema,"luna_pinyin_simp"))
        s.selection=string(raw)+"\t"+(key==' '?"Space":string(1,char(key)));
    }
    if (key!='i' || s.previous!=1 || raw[0]!='i') return;
    auto now=Tick().day();
    auto d=daily[now];
    int deduct=(s.firstI==now && d.keys>0)?1:0;
    string text="今日："+formatted(d.words)+"字/"+formatted(d.keys-deduct)+"键 | 总计："+
                formatted(total.words)+"字/"+formatted(total.keys-deduct)+"键";
    auto first=to_string(daily.begin()->first);
    string since="["+first.substr(0,4)+"-"+first.substr(4,2)+"-"+first.substr(6,2)+"—至今]";
    api->set_property(sid,"eime_summary",text.c_str());
    api->set_property(sid,"eime_since",since.c_str());
  }
  void update(RimeApi* api,RimeSessionId sid) {
    const char* raw=api->get_input(sid);
    auto& s=sessions[sid];
    auto len=raw?strlen(raw):0;
    if (len==s.previous) return;
    Tick tick;
    if (len>s.previous) {
      if (len==2 && raw[0]=='i' && raw[1]=='i') {
        if (s.firstI==tick.day()) record(tick,0,0,1);
      } else {
        record(tick,0,Count(len-s.previous));
      }
    }
    s.firstI=len==1 && raw[0]=='i' && !s.previous ? tick.day():0;
  }
};
unique_ptr<Usage> active;
}
void start(const fs::path& profile) {
  try { active=make_unique<Usage>(profile); } catch (...) { active.reset(); }
}
void stop() { active.reset(); }
void forget(RimeSessionId sid) {if (active) active->sessions.erase(sid);}
void before(RimeApi* api,RimeSessionId sid,int key) {
  if (active && active->enabled) active->prepare(api,sid,key);
}
void after(RimeApi* api,RimeSessionId sid) {
  if (active && active->enabled) active->update(api,sid);
}
void stroke() {
  if (active && active->enabled) active->record(Tick(),0,1);
}
void committed(RimeSessionId sid, const char* utf8) {
  if (!active || !active->enabled || !utf8 || !*utf8) return;
  if (!strcmp(utf8,"ii") || !strncmp(utf8,"今日：",strlen("今日：")) && strstr(utf8," | 总计：")) return;
  Count length=0;
  for (auto p=(const unsigned char*)utf8; *p; ++p) if ((*p&0xc0)!=0x80) ++length;
  auto& selection=active->sessions[sid].selection;
  if (active->review && !selection.empty() && chineseCandidate(utf8))
    active->record(Tick(),length,0,0,selection);
  else active->record(Tick(),length,0);
  selection.clear();
}
}
