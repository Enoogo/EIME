#pragma once
#include <WeaselIPC.h>
#include <rime_api.h>
#include <string>
#include <vector>

std::wstring StrokeHint(const char* code, bool matched);

// A view over one live Rime menu. Never rewrite the pinyin or select a
// candidate just to show a page. Dropping this view restores the original.
class StrokeFilter {
 public:
  explicit StrokeFilter(size_t page_size) : page_size_(page_size) {}
  bool filtering() const { return !prefix_.empty(); }
  std::wstring Hint() const;
  void CopyPage(weasel::CandidateInfo& page) const;
  bool Edit(RimeApi* api, RimeSessionId sid, unsigned code);
  bool ChangePage(RimeApi* api, RimeSessionId sid, bool back);
  bool Highlight(size_t index);
  void Move(RimeApi* api, RimeSessionId sid, bool back);
  bool Select(RimeApi* api, RimeSessionId sid, size_t index) const;
  size_t highlighted() const { return view_.selected - first(); }

 private:
  struct Match {
    int source;
    std::string text, comment;
  };
  struct View {
    std::vector<Match> matches;
    std::vector<size_t> pages{0};
    size_t page = 0, selected = 0;
    int next = 0;
    bool exhausted = false;
  };
  bool FillPage(RimeApi* api, RimeSessionId sid);
  size_t first() const { return view_.pages[view_.page]; }
  size_t end() const {
    return view_.page + 1 < view_.pages.size() ? view_.pages[view_.page + 1] : first();
  }
  const size_t page_size_;
  std::string prefix_;
  View view_;
  std::vector<View> history_;
};
