#include "stdafx.h"
#include "StrokeFilter.h"
#include <StringAlgorithm.hpp>
#include <algorithm>
#include <fstream>
#include <string_view>

namespace {
// One immutable index for every session. Each view points into the original
// bundled table, including alternate stroke orders for the same character.
struct StrokeIndex {
  std::string data;
  std::vector<std::string_view> rows;

  StrokeIndex() {
    std::ifstream file(WeaselSharedDataPath() / "stroke.dict.yaml",
                       std::ios::binary | std::ios::ate);
    auto length = file.tellg();
    if (length <= 0 || length > 16 * 1024 * 1024) return;
    data.resize(size_t(length));
    if (!file.seekg(0).read(data.data(), data.size())) return;
    std::string_view rest(data);
    while (!rest.empty()) {
      auto end = rest.find('\n');
      auto line = rest.substr(0, end);
      auto tab = line.find('\t');
      if (tab >= 1 && tab <= 4 && line.size() > tab + 1 &&
          line.front() != '#' && strchr("hspnz", line[tab + 1]))
        rows.push_back(line);
      if (end == rest.npos) break;
      rest.remove_prefix(end + 1);
    }
    std::sort(rows.begin(), rows.end());
  }

  bool Matches(std::string_view text, std::string_view prefix) const {
    if (text.empty()) return false;
    // Match the displayed character (the last one for a phrase), after
    // simplification. Walk UTF-8 boundaries, including supplementary Han.
    auto start = text.size() - 1;
    while (start && (text[start] & 0xc0) == 0x80) --start;
    auto ch = text.substr(start);
    for (auto it = std::lower_bound(rows.begin(), rows.end(), ch);
         it != rows.end() && it->substr(0, ch.size()) == ch; ++it) {
      if ((*it)[ch.size()] == '\t' && it->substr(ch.size() + 1, prefix.size()) == prefix)
        return true;
    }
    return false;
  }
};

const StrokeIndex& Index() {
  static const StrokeIndex index;
  return index;
}
}  // namespace

bool StrokeFilter::LoadIndex() {
  return !Index().rows.empty();
}

bool StrokeFilter::FillPage(RimeApi* api, RimeSessionId sid) {
  const size_t begin = view_.pages.back();
  const size_t limit = begin + page_size_;
  if (!view_.exhausted && view_.matches.size() <= limit) {
    RimeCandidateListIterator it{};
    if (!api->candidate_list_from_index(sid, &it, view_.next)) return false;
    const int start = view_.next;
    while (view_.matches.size() <= limit) {
      // An incomplete syllable can have thousands of completions. Once
      // there are results, defer a long tail to the next page. Never stop
      // before the first hit or discard the unexamined part of the menu.
      if (view_.next - start >= 384 && view_.matches.size() > begin) break;
      if (!api->candidate_list_next(&it)) {
        view_.exhausted = true;
        break;
      }
      view_.next = it.index + 1;
      if (it.candidate.text && Index().Matches(it.candidate.text, prefix_))
        view_.matches.push_back({it.index, it.candidate.text,
                            it.candidate.comment ? it.candidate.comment : ""});
    }
    api->candidate_list_end(&it);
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
  // Remember the exact page boundaries and selection for Backspace. A
  // longer prefix only needs to retest the matches already displayed.
  history_.push_back(std::move(view_));
  const auto& prior = history_.back();
  view_ = View{};
  view_.next = prior.next;
  view_.exhausted = prior.exhausted;
  for (const auto& item : prior.matches)
    if (Index().Matches(item.text, prefix_)) view_.matches.push_back(item);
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
  if (!filtering()) return L"笔画　h 横　s 竖　p 撇　n 捺/点　z 折";
  std::wstring text = L"笔画　";
  constexpr char keys[] = "hspnz";
  for (auto key : prefix_) text += L"一丨丿丶乙"[strchr(keys, key) - keys];
  if (view_.matches.empty()) text += L"　无匹配";
  return text;
}
