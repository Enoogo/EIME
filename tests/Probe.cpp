#include <windows.h>
#include <WeaselIPC.h>
#include <resource.h>
#include <chrono>
#include <algorithm>
#include <iostream>
#include <vector>

int main(int argc,char** argv) {
  SetConsoleOutputCP(CP_UTF8);
  weasel::Client client;
  for(int i=0;i<150 && !client.Connect();++i) Sleep(100);
  if(!client.Connect()) return 2;
  client.StartSession();
  if(!client.Echo()) return 3;
  if(argc>1 && std::string(argv[1])=="menu"){
    for(auto id : {ID_WEASELTRAY_SETTINGS,ID_WEASELTRAY_DICT_MANAGEMENT,ID_EIME_STATS,
                   ID_EIME_EXPERT,ID_EIME_OPTIONS,ID_EIME_BACKUP,ID_EIME_STORAGE}){
      client.TrayCommand(id);
      Sleep(300);
    }
    client.EndSession();
    return 0;
  }
  auto key=[&](unsigned code) {
    client.ProcessKeyEvent(weasel::KeyEvent(code,0));
    std::wstring result;
    client.GetResponseData([&](LPWSTR buffer,DWORD n) {
      result.assign(buffer,wcsnlen(buffer,n)); return true;
    });
    return result;
  };
  auto type=[&](std::string s) {
    std::wstring r;
    for(auto c:s) r=key(c);
    return r;
  };
  auto check=[&](std::wstring response,std::wstring needle) {
    if(response.find(needle)==std::wstring::npos){
      std::cout<<"Missing "<<wtou8(needle)<<" in "<<wtou8(response).substr(0,950)<<"\n";
      return false;
    }
    std::cout<<"OK "<<wtou8(needle)<<std::endl;
    return true;
  };
  if (argc>1 && std::string(argv[1]).find("digit")==0) {
    bool enabled = std::string(argv[1])!="digit-off";
    bool ok=check(type("3."),enabled?L"commit=.":L"commit=。");
    ok=check(type("14,"),enabled?L"commit=,":L"commit=，") && ok;
    ok=check(type("nihao1"),L"commit=你好") && ok;
    ok=check(key('.'),L"commit=。") && ok;
    client.EndSession();
    return ok?0:6;
  }
  bool ok=check(type("nihao"),L"你好");
  ok=check(key(' '),L"commit=你好") && ok;
  if(argc>1 && std::string(argv[1])=="disabled"){
    bool gone=type("ii").find(L"今日：")==std::wstring::npos;
    client.EndSession();
    return gone && ok ? 0 : 5;
  }
  ok=check(type("ii"),L"今日：") && ok;
  key(0xff1b);
  ok=check(type("eime"),L"Enoogo IME") && ok;
  key(0xff1b);
  ok=check(type("dui"),L"√") && ok;
  key(0xff1b);
  if(argc>1 && std::string(argv[1])=="review") {
    type("ceshi"); ok=check(key('1'),L"commit=测试") && ok;
    type("cancel");key(0xff1b);
  }
  if(argc>1 && std::string(argv[1])=="custom") {
    ok=check(type("eimetest"),L"EIME 测试短语") && ok;
    key(0xff1b);
    ok=check(type("chunrilaixin"),L"春日来信") && ok;
    key(0xff1b);
  } else if(argc>1 && std::string(argv[1])=="benchmark") {
    std::vector<double> times;
    for(int i=0;i<100;++i) for(auto c:std::string("nihao ")){
      auto now=std::chrono::steady_clock::now();
      key(c);
      times.push_back(std::chrono::duration<double,std::milli>(std::chrono::steady_clock::now()-now).count());
    }
    std::sort(times.begin(),times.end());
    std::cout<<"600 IPC keys in ms: p50="<<times[300]<<" p95="<<times[570]<<" p99="<<times[594]<<" max="<<times.back()<<"\n";
  }
  client.EndSession();
  return ok?0:4;
}
