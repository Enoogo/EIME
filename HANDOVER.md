# EIME 维护交接

这份交接给接手本项目的开发者或 AI。使用说明见 [README](README.md)，架构见 [TECHNICAL](TECHNICAL.md)。仓库中的构建脚本均以仓库根目录为工作目录。默认 Windows PowerShell 7，Python 3.11 以上，Git for Windows。

## 1　先确认工作边界

开发机可能正在运行另一套小狼毫和字数统计。原输入法目录只用于最初的只读比对，构建与测试没有任何运行时依赖。不要往旧目录写文件、执行旧目录的迁移脚本、运行小狼毫的退出命令、结束统计进程或在旧用户库上跑测试。尤其不要运行上游 Weasel 的 build.bat，它包含退出已有服务的逻辑。

项目自己的构建工具放在工作区 `tools`，产物临时目录为 `out`，安装包为 `dist`。三者都被 Git 忽略，默认保留。不要为了打包而清空电脑上的程序目录或用户配置。发布也不需要在用户电脑安装 EIME。需要注册测试时使用本仓库的临时 Windows 工作流，或独立虚拟机。

开始前确认状态

```powershell
Get-Location
git status --short --branch
git remote -v
Get-Content VERSION
Get-Process WeaselServer,EimeServer -ErrorAction SilentlyContinue | Select-Object Name,Id,Path
Get-ChildItem tools -Name
```

1.1.0 起，测试的服务、部署器和探针都使用每次新建的 EIME_TEST_SESSION 后缀及一次性用户目录。缺少隔离能力的旧二进制不得直接运行探针。不要从命令行单独启动 probe.exe 或用产品服务执行退出命令。若怀疑隔离失效，改用独立虚拟机。全程不需要退出小狼毫。

## 2　现有机器的最短重建路径

本机工具已经保存在 `tools`，不必再次下载。先确认工作树里的变化再选择命令。项目不需要全局安装 Visual Studio 或改系统 PATH。

```powershell
$env:PYTHONUTF8 = '1'
python -c 'import yaml, pefile'
python build/release.py
```

完整流程包括桌面宿主、原生服务、两个 TSF DLL、编译与交互测试、演示截图、安装包、解包逐文件哈希检查、COM 加载和真实引擎回归。成功后查看 `dist` 及 `out/verified.txt`。命令会刷新仓库内的演示截图，发布前检查差异。若只想迭代一处，请按后文使用单项命令。

## 3　新机器的准备流程

1. 在较短的本地路径检出仓库。准备 Windows x64、Git、Python 3.11、PyYAML、pefile、7-Zip 24.05 或更新版本、.NET Framework 4.8。开发机建议至少预留 8 GB 磁盘空间。真实安装版无需开发工具。
2. 检查 `build/dependencies.json`。它以下载文件名为键，记录上游 URL、SHA-256 与必要的解压目的地。MSVC 和 SDK 请按微软许可使用。无需把单个编译器或整个缓存提交到仓库。
3. 将 `SEVENZIP` 设置为可信的 `7z.exe` 路径。`bootstrap.py` 用 curl 下载资料并逐项验证哈希。Windows SDK 使用 NuGet 文件。MSVC、ATL、CRT 来自微软 VS 17 产品清单。安装包只解压，准备依赖不会执行小狼毫安装器。
4. 运行构建脚本。

```powershell
$env:PYTHONUTF8 = '1'
$env:SEVENZIP = 'C:\Program Files\7-Zip\7z.exe'
python -m pip install PyYAML pefile
python build/bootstrap.py
python build/release.py
```

如用干净容器或虚拟机，首次拉取可能较慢。重新运行准备脚本会复用已经验证的归档。不要把机器专用的绝对路径写入源码。部署器与服务用当前账户的 APPDATA 作为配置根目录。

## 4　工具清单

| 工作区位置 | 内容 | 用法 |
| --- | --- | --- |
| `tools/weasel` | Weasel 0.17.4 参考源码，提交 `9cc96e20dc71b80876b12f689bb5863c76c2a7ed` | 只读比较。`git -C tools/weasel rev-parse HEAD`。项目的实际编译输入在 `native` |
| `tools/librime` | librime 1.13.1 参考源码，提交 `1c23358157934bd6e6d6981f0c0164f05393b497` | 查 ABI、部署任务和配置合并逻辑。公开仓库中已经带有所需 C API 头 |
| `tools/official.exe` | 官方 Weasel 0.17.4.0 发布包 | SHA-256 以 `cf509534` 开头。只作数据和 DLL 来源，不启动安装 |
| `tools/reference` | 官方发行包的解压目录 | 使用 `data` 以及 7-Zip，勿把整个目录打包。这里的同名 rime.dll 可能是 x86 |
| `tools/rimedll/rime.dll` | 核验后的 x64 引擎 | 必须等于 `2d8f1bc3737635a11d9fb1bfca4dc9e70533633930a8a0142a81ca879c39c45b` |
| `tools/boost.7z`、`tools/boost_1_84_0` | Boost 1.84.0 | 只编译所需的序列化和线程源码，生成 `out/x64/boost.lib` 和 `out/x86/boost.lib` |
| `tools/vs/Contents/VC/Tools/MSVC/14.44.35207` | MSVC Hostx64，目标 x64、x86，ATL 与 CRT | `build/native.py` 的 setup 为子进程构造 PATH、INCLUDE、LIB，cl 版本为 19.44 |
| `tools/sdk/c` | Windows SDK 公共头和 rc.exe | NuGet 10.0.26100.3916，内部版本目录 10.0.26100.0 |
| `tools/sdk.x64/c`、`tools/sdk.x86/c` | Windows SDK 两种架构的 um 和 ucrt 库 | 区分宿主和目标位数，不能混用 |
| `tools/nsis` | w64devkit 2.10.0 内的 NSIS，14-Sep-2026.cvs | `Bin/makensis.exe` 生成 amd64-unicode 向导，配套 Include、Stubs、Plugins 要保持一致 |
| `tools/w64devkit.7z.exe`、`tools/compiler` | 官方 w64devkit 自解压归档和核对目录 | 只用 7-Zip 解压，不需全局安装。校验 makensis 摘要与锁定版本一致 |
| `tools/llvm` | 初期准备的 LLVM-MinGW 便携备选工具 | 仅供 PE 或交叉编译排查，正式构建使用 MSVC 与 ATL。新机器无须准备它 |
| `tools/channel.json`、`tools/vs.json` | 开发机当时下载的 Visual Studio 17 清单 | 供更新工具链时核实包 ID、下载 URL 和摘要，日常只读锁文件即可 |
| `tools/*.zip`、`tools/*.log` | 包缓存、构建与测试日志 | 用于离线重试或定位错误，不参与 Git 提交 |
| `tools/port.py`、`tools/port_chart.py`、`tools/firstfix.py` | 一次性导入和最初改写工具 | 历史记录，不能重复执行。会覆盖后续工作。以仓库文件为准 |
| `tools/fetch_sdk.py`、`tools/extra.py`、`tools/lock.py` | 初次提取微软组件和冻结下载清单的临时程序 | 日常获取统一使用 `build/bootstrap.py`，无需重复生成锁 |
| Windows 自带 `Framework64\v4.0.30319\csc.exe` | .NET Framework C# 编译器 | 使用 C# 5 兼容语法，尤其避免在 catch 块里 await。中文源文件指定代码页 65001 |

## 5　常用命令与产物

| 命令 | 适用范围 |
| --- | --- |
| `python build/desktop.py` | 编译正式设置窗口、图标、WPF 控件和嵌入资源 |
| `python build/native.py boost` | 首次构建两种 Boost 静态库 |
| `python build/native.py deploy` | 仅更新部署器及其 IPC 依赖 |
| `python build/native.py tsf` | 更新两种架构的 TSF DLL |
| `python build/native.py server` | 更新 x64 服务和依赖 |
| `python build/native.py` | 完整原生构建，按文件时间复用对象 |
| `python tests/wizard.py` | 从正式安装器提取目录页声明，在没有安装段的预览程序中生成选址截图 |
| `python tests/unicode_path.py` | 在独立的 Unicode 程序与用户路径中验证词库部署、服务和输入 |
| `python tests/metadata.py` | 检查当前构建的安装器、路径检查程序和五个正式运行组件的多语言版本资源。可额外指定单个或多个文件路径 |
| `python tests/location.py` | 验证选址规则，要求先执行打包脚本编译临时选址工具 |
| `python tests/com.py` | 不写注册表测试 COM 工厂和接口 |
| `python tests/menus.py` | 校验默认开启通知区图标，以一次性宿主验证七项菜单路由 |
| `python tests/regression.py` | 检查在线部署、计数开关、关闭时间记录、加密的选词明细与退出刷新 |
| `python tests/engine.py` | 用全新 APPDATA 验证部署、候选、上屏、查询、计数和拼音、笔画按键往返时间 |
| `python tests/interaction.py` | 先跑旧数据、快速计数、选词解码、写入冲突测试，再打开隔离的隐藏 WPF 测试窗，编辑词库及偏好，部署后由真实引擎确认 |
| `python tests/preview.py` | 用确定的模拟数据生成用户文档截图。需有交互式桌面 |
| `python tests/stroke_preview.py` | 在一次性用户目录输入拼音和笔画，用原生候选窗渲染三步截图，检查长笔顺和嵌入式模式 |
| `python build/package.py` | 从已经生成的正式文件按白名单制作安装包，解包验证并写 SHA-256 |
| `python build/release.py` | 本地全流程，不会推送或发布 |

原生构建生成的 `.obj` 和 `.lib` 放在 `out/x86`、`out/x64`。设置应用、前端、正式和测试宿主在 `out/app`。不要把该目录直接压缩上传，因为其中可能有 Preview.exe、测试脚本、导入库和历史残留。`out/payload` 是白名单重建的发行内容。`out/extract-*` 是安装包解压结果。`out/preview`、`out/gui-*` 和 `out/smoke-*` 都是测试数据。正常运行的用户不应使用这些目录。

## 6　排错顺序

- **找不到 OLDNAMES.lib**　核对 CRT 的 Desktop、OneCore Desktop 与 Store 包是否都已解压。单独准备 Desktop 缺少部分链接文件。
- **无法启动 cl 或 rc**　核对 Hostx64 的工具和语言资源、Windows SDK 公共包，以及 SDK 内部版本。请求的是目标架构的 link.exe，不是随 PATH 碰巧找到的同名程序。
- **图标和中文资源乱码**　检查 rc 的 UTF-8 代码页与 NSIS 的 INPUTCHARSET。原始上游文件有 UTF-16 和 UTF-8 两种，仓库中的资源已转换。
- **输入法不出现**　先跑两个 COM 测试，再看安装工作流内的两个注册表视图、0804 语言配置、运行路径和 Windows 语言。安装目录有 DLL 不能说明注册成功。
- **部署成功但词条没更新**　检查词典名、扩展表版本、编译依赖时间、编码合法性和临时目录下的 Rime 日志。先以新用户目录验证再尝试更新逻辑。
- **部署期间看起来没响应**　区分冷编译与重复部署。首次编译包含整本拼音表。不要直接终止原输入法或其他统计进程。
- **GitHub API 请求失败**　先检查远程仓库地址与 Git Credential Manager 账户。禁止把口令写入 URL、源码、日志或命令参数。`build/github.py` 使用现有凭据在进程内发起请求，不打印它们。

## 7　发布检查清单

1. 修改 `VERSION`，编写 `releases/v版本号.md`。核对安装器固定 GUID、应用路径和卸载清单。兼容升级要保留上一版的组件文件清单。
2. 运行完整本地流程。检查 `Pictures` 只含模拟界面，不能提交测试失败截图。确认 `defaults` 只有通用默认数据。
3. 检查 `git diff --cached --stat`、`git diff --cached --check` 以及发布程序的文件哈希。不要把真实用户目录、运行日志、词库数据库、历史报告、统计内容或 API 凭据加入仓库。
4. 将核对过的提交和明确版本标签推送至 `Enoogo/EIME`。已有标签不得重写，发布有问题的版本应保留记录并使用下一个版本修复。
5. 本地运行 `python build/github.py publish`，生成草稿，上传安装包与校验文件，核对摘要后转成预发布。运行 `python build/github.py dispatch` 触发 Windows 安装验证。`python build/github.py status` 检查工作流和失败步骤。
6. 工作流通过且提交匹配时，用 `python build/github.py stable` 发布正式版本，再用 `python build/github.py verify` 核对公开资产。测试失败时保留预发布标记，修复后重测。脚本不自动修改凭据、不强制推送、不覆盖已经公开的安装程序。
7. 复查发布页和下载 URL。若 Windows 上尚无可信代码签名，请说明未签名，不能要求用户关闭系统安全功能。

### 敏感配置和回归数据

发布前复核 `private`、`out`、`tools`、`dist` 均未被 Git 追踪，手动选择安装包和同名摘要作为发布资产。个人短语和个人版安装程序只放在 `private`，不得上传公共仓库。不要提交 `.pinyin`、`.times`、`.counts`、明细副本、旧目录关联、本地缓存或未核对的截图。`tests/preview.py` 用模拟拼音创建受保护的演示数据，截图应显示这些示例，不能挂载现用个人目录。

### 1.2.0 选址与存储检查

- `installer/Location.cs` 由构建机自带的 .NET Framework 编译器生成 `out/EimeLocation.exe`。安装器将其放入临时插件目录。打包后也会验证该文件的 SHA-256。
- 静默部署可在一次性测试机上执行 `EIME-1.3.5-Windows-x64-Setup.exe /S /D=D:\应用程序\EIME`。NSIS 的 `/D=` 必须最后出现，整个目录值不要另加引号。日常安装直接在向导选择路径。切勿为了本机验证而注册、卸载或重启正在使用的输入法。
- 运行 `python tests/interaction.py` 会核对存储分类、时间戳大小、分配空间、路径句柄和图表颜色。`python tests/preview.py` 会刷新存储总览和明细截图。预览报告对本机路径做替换，仍需人工检查。
- Windows 工作流使用四台临时主机分别验证默认、自选路径、从 1.3.4 原地升级及换目录升级。注意核对中文路径、安装目录注册值、启动项、存储快捷方式、用户文件和卸载过程。升级基准来自已发布的正式包，更新基准时同时更新摘要。

### 1.2.2 发布者和测试

`build/branding.py` 维护 EIME 自有程序的公司名和署名。`build/native.py` 将字段传给资源编译器，`build/desktop.py` 为托管组件生成独立的程序集属性。`build/package.py` 把发行者传给 NSIS，并在解包后执行 `tests/metadata.py`。Windows 安装工作流还要核对已启动的算法服务及卸载器。微软和 Rime 的二进制依赖必须保留原文件。

更新版本时，先确认上一版升级基准及 SHA-256，再核对新服务器的产品版本与文件公司名。Windows 的 Authenticode 签名是另一项验证。没有代码签名证书时，应明确告诉用户这一限制。

### 1.3.1 迁移回归

使用 tests/interaction.py 检查普通和解除上限的分钟图、完整 ZIP、统计目录联接、校验失败、真实学习数据库、自动重启和恢复后再选词。检查按分钟连续展示、旧明细 ZIP 去重、备份被锁时停止升级、自动备份和部署后的摘要核对。桌面组件优先 32 位，服务和部署器为 64 位，需保留跨架构恢复测试。上一版文件清单在 installer/legacy-files.txt，供原地升级时清理旧文件。个人归档不要放进待提交或发布目录。

### 1.3.2 图表回归

检查圆形日期按钮、非零极小色段、86,400 个分钟分组的滑块长度和两端。图表设置需要同时覆盖升级前无 render_keys 字段、开关持久化、已打开的明细窗口切换、数字 0–9、旧功能键、原文空格和时间戳精度。检查内存时在同一设置窗口切换所有页面、解锁分钟范围，反复展开单日和跨月明细与时间戳。使用进程峰值工作集，按 1 MB 等于 1,000,000 字节换算，单列私有提交量。屏幕、系统组件、DPI 和数据量会影响结果。

### 1.3.5 反引号查字与索引检查

- 按顺序运行 `tests/regression.py` 和 `tests/interaction.py`。分别模拟旧版 `eime/stroke_tab` 为 true 和 false，确认 Tab 不触发查字，反引号都能使用。保存偏好后检查已删除的开关不会重新出现。旧版源补丁只在正常保存时重写。
- 检查 `yi` 的首屏没有“钇”，按反引号后补 `phhhzz` 可选中“钇”，退格可纠错，再按反引号能恢复原页和原高亮。核对无匹配、空格、数字键、鼠标选字和 `nihao` 末字筛选。没有拼音时，反引号加 `hspn` 应查到“木”。左栏七项按钮上下各留 3 DIP，容纳焦点描边。
- `build/release.py` 和 `build/package.py` 共用 `shared_data` 准备内置方案与 Lua 扩展。单独迭代共享数据可运行 `python -c "import sys; sys.path.insert(0,'build'); from package import APP, shared_data; shared_data(APP/'data')"`。不要只把原版 data 目录复制到测试程序。
- `tests/unicode_path.py` 会在临时程序副本部署后移开源词典，再启动隔离服务，检查两条路径都可依靠 Rime 已有的三个编译文件工作。不要在真实安装目录移走源词典，重新部署需要它。
- 运行 `tests/engine.py` 核对 x86、x64 的 1,000 次拼音加笔画按键、累计字数与键数，确认输入服务没有逐笔写入属性变更日志。更换 Weasel 数据时复核 `stroke.dict.yaml` 的最长编码以及例字的笔顺。
- `tests/preview.py` 生成 `Pictures/stroke.png` 笔顺图和 `Pictures/shortcuts.png` 快捷键截图。检查反引号键帽显示完整，截图中不应有 Tab 查字开关。

`tests/stroke_preview.py` 仅在测试编译时启用 `EIME_PANEL_PREVIEW`。它从一次性服务读取候选，使用正式布局和绘制代码，直接导出离屏位图，不截取桌面。检查 `pinyin-yi.png`、`pinyin-filter.png` 和 `pinyin-y.png` 中的右上角笔画、序号和简体字。更换词典后请同步核对文档中的示例顺序。

## 8　进一步完善

继续测试真实输入焦点、应用隔离、多屏缩放、会话切换和异常断电。统计数据量变大后可增加每月索引。优先用固定输入样本比较准确性、吞吐和内存。调试用例只用模拟短语，用户反馈请主动要求脱敏。
