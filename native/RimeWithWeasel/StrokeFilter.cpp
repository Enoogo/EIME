#include "stdafx.h"
#include "StrokeFilter.h"
#include <algorithm>
#include <sstream>

bool StrokeFilter::FillPage(RimeApi* api, RimeSessionId sid) {
  const size_t begin = view_.pages.back();
  const size_t limit = begin + page_size_;
  if (!view_.exhausted && view_.matches.size() <= limit) {
    // Rime's Lua binding has access to ReverseLookup. Query a page at a
    // time and retain the original indices for selection and learning.
    auto query = prefix_ + " " + std::to_string(view_.next) + " " +
                 std::to_string(limit + 1 - view_.matches.size());
    api->set_property(sid, "_eime_stroke_hits", "");
    api->set_property(sid, "_eime_stroke_query", query.c_str());
    char result[2048]{};
    if (!api->get_property(sid, "_eime_stroke_hits", result, sizeof(result)-1))
      return false;
    std::istringstream hits(result);
    int next = 0, index = 0;
    if (!(hits >> next)) return false;
    while (hits >> index && index >= 0 && view_.matches.size() <= limit) {
      RimeCandidateListIterator it{};
      if (!api->candidate_list_from_index(sid, &it, index)) break;
      if (api->candidate_list_next(&it) && it.candidate.text)
        view_.matches.push_back({it.index, it.candidate.text,
                                 it.candidate.comment ? it.candidate.comment : ""});
      api->candidate_list_end(&it);
    }
    view_.exhausted = next < 0;
    view_.next = next;
  }
  if (view_.matches.size() == begin) return false;
  view_.pages.push_back((std::min)(view_.matches.size(), limit));
  return true;
}

bool StrokeFilter::Edit(RimeApi* api, RimeSessionId sid, unsigned code) {
  if (code == ibus::BackSpace) {
    if (prefix_.empty()) return false;
    prefix_.pop_back();
    view_ = std::move(history_.back());
    history_.pop_back();
    return false;
  }
  if (prefix_.size() >= 64) return false;
  prefix_ += char(code);
  // Only live filter pages are retained. Backspace restores the previous
  // selection immediately, without looking up its strokes again.
  history_.push_back(std::move(view_));
  view_ = View{};
  FillPage(api, sid);
  return true;
}

bool StrokeFilter::ChangePage(RimeApi* api, RimeSessionId sid, bool back) {
  if (back) {
    if (view_.page == 0) return false;
    --view_.page;
  } else {
    if (view_.matches.empty() || (view_.page + 2 >= view_.pages.size() && !FillPage(api, sid)))
      return false;
    ++view_.page;
  }
  view_.selected = first();
  return true;
}

void StrokeFilter::Move(RimeApi* api, RimeSessionId sid, bool back) {
  if (back) {
    if (view_.selected > first()) --view_.selected;
    else if (ChangePage(api, sid, true)) view_.selected = end() - 1;
  } else if (view_.selected + 1 < end()) {
    ++view_.selected;
  } else {
    ChangePage(api, sid, false);
  }
}

bool StrokeFilter::Highlight(size_t index) {
  if (index >= end() - first()) return false;
  view_.selected = first() + index;
  return true;
}

bool StrokeFilter::Select(RimeApi* api, RimeSessionId sid, size_t index) const {
  if (index >= end() - first()) return false;
  return api->select_candidate(sid, view_.matches[first() + index].source);
}

void StrokeFilter::CopyPage(weasel::CandidateInfo& page) const {
  page.currentPage = int(view_.page);
  page.highlighted = int(highlighted());
  page.is_last_page = view_.exhausted && end() == view_.matches.size();
  for (size_t i = first(); i < end(); ++i) {
    page.candies.emplace_back(escape_string(u8tow(view_.matches[i].text)));
    page.comments.emplace_back(escape_string(u8tow(view_.matches[i].comment)));
    page.labels.emplace_back(std::to_wstring((i - first() + 1) % 10));
  }
}

std::wstring StrokeFilter::Hint() const {
  return StrokeHint(prefix_.c_str(), !view_.matches.empty());
}

std::wstring StrokeHint(const char* code, bool matched) {
  if (!*code) return L"笔画　h 横　s 竖　p 撇　n 捺/点　z 折";
  std::wstring text = L"笔画　";
  constexpr char keys[] = "hspnz";
  for (; *code; ++code)
    if (auto pos = strchr(keys, *code)) text += L"一丨丿丶乙"[pos - keys];
  if (!matched) text += L"　无匹配，按退格修改";
  return text;
}
