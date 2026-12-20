#include <windows.h>
#include <WeaselIPC.h>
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
  bool ok=check(type("nihao"),L"你好");
  ok=check(key(' '),L"commit=你好") && ok;
  ok=check(type("ii"),L"今日：") && ok;
  key(0xff1b);
  ok=check(type("eime"),L"Enoogo IME") && ok;
  key(0xff1b);
  ok=check(type("dui"),L"√") && ok;
  key(0xff1b);
  if(argc>1 && std::string(argv[1])=="custom") {
    ok=check(type("eimetest"),L"EIME 测试短语") && ok;
    key(0xff1b);
    ok=check(type("chunrilaixin"),L"春日来信") && ok;
    key(0xff1b);
  } else if(argc>1) {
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
