#include <windows.h>
#include <WeaselIPC.h>
#include <ResponseParser.h>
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
  bool handled=false;
  auto key=[&](unsigned code, unsigned mask=0) {
    handled=client.ProcessKeyEvent(weasel::KeyEvent(code,mask));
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
  const std::string mode=argc>1?argv[1]:"";
  if (mode=="filter") {
    bool ok=true;
    auto require=[&](bool value,const char* test) {
      if(!value) {std::cerr<<"Failed: "<<test<<std::endl;ok=false;}
    };
    auto parse=[&](std::wstring r){
      weasel::Context ctx;
      weasel::Status status;
      weasel::Config config;
      weasel::UIStyle style;
      weasel::ResponseParser parser(nullptr,&ctx,&status,&config,&style);
      require(parser(r.data(),UINT(r.size())),"Candidate parser");
      return ctx;
    };
    auto original=type("yi");
    require(original.find(L"钇")==std::wstring::npos,"Rare character starts beyond the first page");
    auto hint=parse(key(ibus::Tab));
    require(handled && hint.strokes.find(L"n 捺/点")!=std::wstring::npos &&
            hint.preedit.str==parse(original).preedit.str,"Hint is separate from pinyin");
    key(ibus::Tab,ibus::RELEASE_MASK);
    auto partial=parse(type("ph"));
    require(partial.preedit.str==hint.preedit.str && partial.strokes==L"笔画　丿一" &&
            std::any_of(partial.cinfo.candies.begin(),partial.cinfo.candies.end(),
                [](const weasel::Text& word){return word.str==L"钇";}),"Filter all pages");
    auto exact=parse(type("hhzz"));
    require(exact.cinfo.candies.size()==1 && exact.cinfo.candies[0].str==L"钇" &&
            exact.strokes==L"笔画　丿一一一乙乙","Complete code");
    require(check(type("h 1"),L"无匹配"),"No fallback to unfiltered choice");
    require(parse(key(ibus::BackSpace))==exact,"Correct last stroke");
    require(key(ibus::Tab)==original,"Tab restores original order and cursor");
    key('=');auto page=key(ibus::Down);
    key(ibus::Tab);auto first=key('p');
    require(key('=')!=first && key('-')==first,"Filtered page navigation");
    require(key(ibus::Tab)==page,"Restore previous page and highlight");
    client.ClearComposition();
    type("yi");key(ibus::Tab);type("phhhzz");
    require(check(key(' '),L"commit=钇"),"Use original Rime index for Space");
    type("yi");key(ibus::Tab);
    require(check(type("phhhzz1"),L"commit=钇"),"Number selection");
    type("yi");key(ibus::Tab);type("phhhzz");
    client.SelectCandidateOnCurrentPage(0);
    require(check(key(ibus::Select),L"commit=钇"),"Mouse selection");
    type("yi");key(ibus::Tab);
    auto list=parse(type("ph"));
    key(ibus::Down);
    require(list.cinfo.candies.size()>1 &&
            check(key(ibus::Return),L"commit="+list.cinfo.candies[1].str+L"\n"),"Arrow selection");
    type("nihao");key(ibus::Tab);
    require(check(type("zphzsh "),L"commit=你好"),"Filter a phrase by its last character");
    type("shi");key(ibus::Tab);
    auto none=parse(type("phhhzz"));
    require(none.cinfo.empty() && none.strokes.find(L"无匹配")!=std::wstring::npos,
            "Same strokes cannot return unrelated pinyin");
    auto longCode=parse(type(std::string(58,'s')));
    require(longCode.strokes.find(std::wstring(58,L'丨'))!=std::wstring::npos,
            "Keep all 64 strokes");
    require(parse(key(ibus::Escape)).strokes.empty(),"Escape leaves filter");
    client.ClearComposition();
    type("ni");key(ibus::Tab);type("ps");key(ibus::Tab);
    require(check(type("hao "),L"commit=你好"),"Continue typing after restoring pinyin");
    type("yi");key(ibus::Tab);type("ph");client.ClearComposition();
    require(check(type("nihao "),L"commit=你好"),"Clear filter with composition");
    type("ii");
    require(key(ibus::Tab).find(L"ctx.strokes=")==std::wstring::npos,"Keep statistics command");
    client.EndSession();
    return ok?0:10;
  }
  if (mode=="tab-off" || mode=="tab-ascii") {
    auto response=key(ibus::Tab);
    bool ok=!handled && check(response,L"status.composing=0");
    if (mode=="tab-ascii")
      ok=check(response,L"status.ascii_mode=1") && ok;
    else {
      type("nihao");
      ok=key(ibus::Tab).find(L"ctx.strokes=")==std::wstring::npos && ok;
      client.ClearComposition();
      ok=check(type("`hspn "),L"commit=木") && ok;
    }
    client.EndSession();
    return ok?0:7;
  }
  if (mode=="strokes") {
    bool ok=true;
    auto require=[&](bool value,const char* test) {
      if (!value) {std::cerr<<"Failed: "<<test<<std::endl;ok=false;}
    };
    auto start=[&]() {
      auto r=key(ibus::Tab);
      require(handled && r.find(L"ctx.cand=")==std::wstring::npos &&
              r.find(L"h 横　s 竖　p 撇　n 捺/点　z 折")!=std::wstring::npos,
              "Five-key hint without punctuation");
      key(ibus::Tab,ibus::RELEASE_MASK);
    };
    for (int mask:{ibus::SHIFT_MASK,ibus::CONTROL_MASK,ibus::ALT_MASK,ibus::RELEASE_MASK}) {
      auto r=key(ibus::Tab,mask);
      require(!handled && r.find(L"status.composing=0")!=std::wstring::npos,"Modified Tab or release");
    }
    start();
    auto tab=key(ibus::Tab);
    require(!handled && tab.find(L"status.composing=0")!=std::wstring::npos,"Pass second Tab through");
    start();
    require(check(key(ibus::BackSpace),L"status.composing=0"),"Empty backspace");
    start();
    require(check(type("hs"),L"十"),"Partial code");
    require(check(type("pn"),L"笔画　一丨丿丶"),"Stroke display");
    require(check(key(' '),L"commit=木"),"Space");
    require(check(type("nihao "),L"commit=你好"),"Pinyin after selection");
    start();
    require(check(type("szhs1"),L"commit=中"),"Turn and number");
    start();
    require(check(type("nszszh "),L"commit=问"),"Dot");
    start();
    require(check(type("pn2"),L"commit=入"),"Second candidate");
    start();
    type("pn");
    require(check(key(ibus::KP_2),L"commit=入"),"Keypad selection");
    start();
    require(check(type("hhhhh "),L"无匹配"),"No raw commit");
    require(check(key(ibus::BackSpace),L"ctx.cand="),"Recover by backspacing");
    require(check(key(ibus::Escape),L"status.composing=0"),"Escape");
    start();
    auto limit=type(std::string(64,'h'));
    require(limit==key('h') && key(ibus::BackSpace)!=limit,"Bound repeated keys and allow correction");
    key(ibus::Escape);
    start();
    require(check(type("x 1"),L"笔画"),"Invalid letter and empty selection");
    auto first=key('h');
    auto second=key('=');
    require(second.find(L"ctx.cand=")!=std::wstring::npos && first!=second,"Next page");
    require(key('-')==first,"Previous page");
    require(key(']')==second && key('[')==first,"Bracket paging");
    key('s');key(ibus::BackSpace);
    require(check(type("spn"),L"木"),"Correct one stroke");
    require(check(key(ibus::Return),L"commit=木"),"Enter");
    start();
    type("pn");key(ibus::Down);
    require(check(key(' '),L"commit=入"),"Select with arrow");
    start();
    type("hspn");client.SelectCandidateOnCurrentPage(0);
    require(check(key(ibus::Select),L"commit=木"),"Mouse selection");
    start();
    type("hs");client.FocusOut();client.FocusIn();
    require(check(type("nihao "),L"commit=你好"),"Focus change");
    type("nihao");
    require(check(key(ibus::Tab),L"ctx.strokes=笔画"),"Pinyin filtering");
    client.ClearComposition();
    key(ibus::F4);
    auto menu=key(ibus::Tab);
    require(menu.find(L"ctx.preedit=笔画")==std::wstring::npos &&
            menu.find(L"ctx.strokes=")==std::wstring::npos,"Scheme menu");
    key(ibus::Escape);
    client.EndSession();
    return ok?0:8;
  }
  auto benchmark=[&](bool stroke,bool filtered=false) {
    const char* codes[]={"hspn","szhs","nppn","szhh"};
    const wchar_t* words[]={L"木",L"中",L"火",L"日"};
    std::vector<double> times;
    times.reserve(filtered?1000:600);
    for(int i=0;i<100;++i) {
      std::string sequence=filtered?"yi\tphhhzz ":stroke?std::string("\t")+codes[i%4]+" ":"nihao ";
      std::wstring result;
      for(auto c:sequence) {
        auto now=std::chrono::steady_clock::now();
        result=key(c=='\t'?ibus::Tab:c);
        times.push_back(std::chrono::duration<double,std::milli>(std::chrono::steady_clock::now()-now).count());
      }
      std::wstring expected=std::wstring(L"commit=")+(filtered?L"钇":stroke?words[i%4]:L"你好")+L"\n";
      if(result.find(expected)==std::wstring::npos) return check(result,expected);
    }
    std::sort(times.begin(),times.end());
    auto n=times.size();
    std::cout<<(filtered?"Pinyin + stroke":stroke?"Stroke":"Pinyin")<<" "<<n<<" IPC keys in ms: p50="<<times[n/2]
             <<" p95="<<times[n*95/100]<<" p99="<<times[n*99/100]<<" max="<<times.back()<<"\n";
    return true;
  };
  if(mode=="stroke-benchmark") {
    bool ok=benchmark(true) && benchmark(false,true);
    client.EndSession();
    return ok?0:9;
  }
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
    key(ibus::Tab);
    ok=check(type("hspn "),L"commit=木") && ok;
    type("yi");key(ibus::Tab);
    ok=check(type("phhhzz "),L"commit=钇") && ok;
  }
  if(argc>1 && std::string(argv[1])=="custom") {
    ok=check(type("eimetest"),L"EIME 测试短语") && ok;
    key(0xff1b);
    ok=check(type("chunrilaixin"),L"春日来信") && ok;
    key(0xff1b);
  } else if(argc>1 && std::string(argv[1])=="benchmark") {
    ok=benchmark(false) && ok;
  }
  client.EndSession();
  return ok?0:4;
}
