# EIME 第三方组件说明

EIME 是对 Windows Rime 前端的独立修改发行版，项目名称为 Enoogo IME。它与 Rime、微软及其他上游维护者没有官方隶属关系。源代码与构建脚本见 [Enoogo/EIME](https://github.com/Enoogo/EIME)。每份发行包对应同名版本标签。

| 组件 | 来源和使用方式 | 许可文件 |
| --- | --- | --- |
| Weasel | [0.17.4 源码](https://github.com/rime/weasel/tree/0.17.4)，改动包括独立注册、应用菜单、管道隔离、部署、统计与构建 | [GPLv3](LICENSE) |
| librime | [1.13.1](https://github.com/rime/librime/tree/1.13.1)，引擎来自官方 [Weasel 安装包](https://github.com/rime/weasel/releases/tag/0.17.4)，未经二进制修改 | [BSD](licenses/librime.txt) |
| 拼音、笔画、仓颉、注音、词频和通用数据 | [rime-luna-pinyin](https://github.com/rime/rime-luna-pinyin)、[rime-stroke](https://github.com/rime/rime-stroke)、[rime-cangjie](https://github.com/rime/rime-cangjie)、[rime-bopomofo](https://github.com/rime/rime-bopomofo)、[rime-terra-pinyin](https://github.com/rime/rime-terra-pinyin)、[rime-essay](https://github.com/rime/rime-essay)、[rime-prelude](https://github.com/rime/rime-prelude)，以发行版中的数据源文本提供 | [LGPLv3 等原项目条款](licenses/rime-rime-luna-pinyin.txt)，见各数据源文件和 licenses 目录 |
| Rime-input-count | 图表、布局和交互来自 Rime-input-count contributors，已改造成桌面 WebView2 内嵌实现。统计思路参考 [ramonmi 的输入计数](https://gist.github.com/ramonmi/b1ac25bbe017c375b17fe23f0158d878) | [MIT](licenses/Rime-input-count.txt) |
| Material Symbols Rounded | 谷歌符号字体子集，离线使用 | [Apache 2.0](licenses/Material-Symbols.txt) |
| WebView2 | [Microsoft WebView2](https://developer.microsoft.com/microsoft-edge/webview2/)，使用微软发布的托管程序集、原生加载器及运行时引导程序 | [微软许可](licenses/WebView2.txt) 和 [通知](licenses/WebView2-NOTICE.txt) |
| WTL、Boost | Windows Template Library 10 和 Boost 1.84.0，供前端构建使用 | [MS-PL](licenses/WTL-MS-PL.txt)、[Boost 1.0](licenses/boost.txt) |
| 引擎相关依赖 | [OpenCC](https://github.com/BYVoid/OpenCC)、[librime-lua](https://github.com/hchunhui/librime-lua)、[LevelDB](https://github.com/google/leveldb)、[glog](https://github.com/google/glog)、[marisa-trie](https://github.com/s-yata/marisa-trie)、[yaml-cpp](https://github.com/jbeder/yaml-cpp) | 见 [licenses](licenses) 中相应组件文本 |

EIME 的文件公司名标明本发行版由 Enoogo 发布。上游 Weasel 的作者和来源仍保留在源码、许可与本说明中。上游资源原署名为“式恕堂”和“Copyleft RIME Developers”。

前端沿用上游版权与许可，EIME 的新增和修改代码以 GPLv3 发布。各第三方组件保留各自原有权利和声明。构建所用微软编译器、SDK 和其他工具的完整缓存不随应用分发。
