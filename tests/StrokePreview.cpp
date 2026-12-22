#include <WeaselUI/stdafx.h>
#include <WeaselUI/Layout.h>
#include <WeaselIPC.h>
#include <ResponseParser.h>
#include <iostream>

using namespace weasel;
CAppModule _Module;
static const wchar_t* shot;
static int renders;

static void Require(bool ok, const char* message) {
  if (!ok) { std::cerr << message << std::endl; exit(2); }
}

// Called by the test-only build of WeaselPanel, before the layered window
// would have been updated. No desktop pixels or real input are involved.
void CheckPanel(HDC dc, const CRect& bounds, Layout& layout, const Context& ctx) {
  if (!ctx.strokes.empty()) {
    auto rect = layout.strokeRect;
    Require(!rect.IsRectEmpty() && bounds.PtInRect(rect.TopLeft()) &&
            rect.right <= bounds.right && rect.bottom <= bounds.bottom, "Stroke label clipped");
    Require(rect.top == layout.offsetY + layout.real_margin_y &&
            rect.right == bounds.right - layout.offsetX - layout.real_margin_x, "Top right alignment");
    CRect overlap;
    for (int i=0; i<int(ctx.cinfo.candies.size()); ++i)
      Require(!overlap.IntersectRect(rect, layout.GetCandidateRect(i)), "Overlapping candidate");
    if (!layout.IsInlinePreedit())
      Require(!overlap.IntersectRect(rect, layout.GetPreeditRect()), "Overlapping pinyin");
    auto text=layout.strokeText;
    text.erase(std::remove_if(text.begin(),text.end(),[](wchar_t ch){
      return ch==L'\n' || ch==L'\u2009';
    }),text.end());
    Require(text==ctx.strokes,"Missing strokes");
    ++renders;
  }
  if (!shot) return;
  int w=bounds.Width(), h=bounds.Height();
  std::vector<BYTE> pixels(w*h*4);
  BITMAPINFO bi{};
  bi.bmiHeader={sizeof(BITMAPINFOHEADER),w,-h,1,32,BI_RGB};
  auto bitmap=static_cast<HBITMAP>(GetCurrentObject(dc,OBJ_BITMAP));
  Require(GetDIBits(dc,bitmap,0,h,pixels.data(),&bi,DIB_RGB_COLORS)==h,"Read panel bitmap");
  Gdiplus::Bitmap output(w,h,w*4,PixelFormat32bppPARGB,pixels.data());
  const CLSID png={0x557cf406,0x1a04,0x11d3,{0x9a,0x73,0,0,0xf8,0x1e,0xf3,0x2e}};
  Require(output.Save(shot,&png)==Gdiplus::Ok,"Save panel");
  shot=nullptr;
}

int main() {
  Require(!EimeInstanceSuffix().empty(),"Isolated profile required");
  CoInitialize(nullptr);
  _Module.Init(nullptr,GetModuleHandle(nullptr));
  Client client;
  for(int i=0;i<150&&!client.Connect();++i) Sleep(100);
  Require(client.Connect(),"Test service unavailable");
  client.StartSession();
  UI ui;
  Context ctx;
  Status status;
  Config config;
  std::wstring committed;
  auto read=[&](){
    ctx=Context();
    ResponseParser parser(&committed,&ctx,&status,&config,&ui.style());
    Require(client.GetResponseData(std::ref(parser)),"Read response");
  };
  read();
  Require(ui.style().font_point>0 && ui.Create(nullptr),"Initialize candidate renderer");
  ui.UpdateInputPosition(RECT{100,100,101,120});
  auto type=[&](const std::string& keys,const wchar_t* file){
    for(auto c:keys) {
      Require(client.ProcessKeyEvent(KeyEvent(c=='\t'?ibus::Tab:c,0)),"Input failed");
      read();
    }
    shot=file;
    ui.Update(ctx,status);
    Require(!shot,"Missing redraw");
  };
  type("yi",L"pinyin-yi.png");
  type("\tphhh",L"pinyin-filter.png");
  Require(std::any_of(ctx.cinfo.candies.begin(),ctx.cinfo.candies.end(),
      [](const Text& t){return t.str==L"钇";}),"Missing filtered character");
  type("zz",L"pinyin-y.png");
  Require(ctx.cinfo.candies.size()==1 && ctx.cinfo.candies.front().str==L"钇","Full code");
  type("h",nullptr);
  Require(ctx.cinfo.empty(),"Unexpected match");
  for(auto mode:{UIStyle::LAYOUT_VERTICAL,UIStyle::LAYOUT_HORIZONTAL,UIStyle::LAYOUT_VERTICAL_TEXT}){
    for(bool inlined:{false,true}){
      int previous=renders;
      ui.style().layout_type=mode;
      ui.style().inline_preedit=inlined;
      ui.style().client_caps=inlined?INLINE_PREEDIT_CAPABLE:0;
      ctx.strokes=L"笔画　"+std::wstring(64,inlined?L'丨':L'一')+L"　无匹配";
      ui.Update(ctx,status);
      Require(renders>previous,"Missing wrapped label");
    }
  }
  client.ClearComposition();
  client.EndSession();
  ui.Destroy(true);
  _Module.Term();
  CoUninitialize();
  std::cout<<"Native stroke panel and long labels verified"<<std::endl;
}
