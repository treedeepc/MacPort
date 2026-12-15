# MacPort 0.6.3 · macOS File Systems for Windows

[English](README.md) · **简体中文**

TreeDeep 出品。此版本为本机开发的 x86 / x64 测试版。APFS 可尝试解锁并以只读盘符挂载，HFS+ 仅支持应用内浏览、单文件导出。未签名，限可信设备使用。不能替代备份。

## 界面与启动

点击侧栏底部的齿轮或右键托盘图标选择「设置」。语言默认跟随 Windows 显示语言，未匹配时使用英语。切换语言后，托盘菜单、各盘符子菜单和悬停提示会立即同步。外观可跟随系统或指定浅色、深色。开机自启默认关闭，开启后登录当前 Windows 账户时在托盘启动。托盘「关于 MacPort」或侧栏版本号可查看版本信息。

支持简体中文、繁體中文、English、Español、Français、Deutsch、Português、Русский、日本語、한국어、العربية 和 हिन्दी。阿拉伯语界面从右向左排列，路径、盘符和容量单位保留从左向右的顺序。安装向导、许可说明与隐私政策目前为简体中文，安装包还附有英文 GPL 原文。界面文案来自 `src/MacPort/Languages.txt`，构建时嵌入程序。

## 在本机使用

1. 先确认同一卷没有在 Paragon 或其他工具中挂载。遇到 Windows 初始化、格式化或修复提示请取消。请勿在两个应用同时访问期间操作源盘。
2. 本地构建后，从 dist 选择与 Windows 位数一致的安装包。64 位选 x64，32 位选 x86。Lite 缺少 .NET Framework 4.8 时自动从微软下载并安装，离线安装请选 Full。完成页默认勾选「启动 MacPort」，如需稍后启动可取消勾选。从桌面或开始菜单也可打开 MacPort，在普通桌面会话中运行。选择 APFS 实盘时会单独弹出 UAC，请核对程序路径。不要以管理员身份启动主窗口，以免资源管理器看不到盘符。HFS+ 物理盘浏览仍需管理员权限。插盘后点击「重新检测设备」，再点左侧的 APFS 分区。可选启动参数 --inspect 会在仅找到一个支持的 APFS 分区时读取卷信息。
3. 核对卷名和容量。加密卷只在本机密码框输入 APFS 卷密码。选择空闲盘符，点击「解锁并挂载」。从 D: 到 Z: 按字母升序排列，跳过已占用的盘符，默认选择第一个可用盘符。在「此电脑」或「在资源管理器中打开」浏览。复制到 Windows 后请对照 Mac 上的原始文件验证。
4. 安装或升级会请求自动卸载 MacPort 盘符并退出。请提前完成复制并关闭文件。关闭或最小化窗口将隐藏到系统托盘，已挂载的盘符继续可用。左键单击托盘图标或再次启动可恢复窗口。右键可打开盘符、卸载或退出。拔盘前先关闭占用文件，再点击「卸载盘符」，确认盘符消失后使用 Windows 安全弹出。从托盘退出 MacPort 会卸载盘符，卸载不代表可以直接拔盘。
5. 无需真实硬盘即可试用。普通权限启动，准备好测试镜像后，在开发目录打开 tests\fixtures\sample.apfs 可挂载空白 Studio 卷。打开 tests\fixtures\files.hfs 可浏览并导出中文测试文件。

## 密码与自动挂载

在实体 APFS 磁盘详情中可选「记住密码」与「自动挂载」，默认关闭。首次挂载成功后，密码通过 Windows DPAPI 按当前用户加密保存。已保存密码时，输入框显示固定八个黑点，可直接解锁。输入新密码后，删除全部输入可恢复使用已保存的密码。加密卷开启自动挂载会同时选择记住密码。点击「清除保存密码」可删除保存的凭据并关闭自动挂载。已解锁的卷仍需手动卸载。仅在可信的个人账户上启用。
MacPort 启动或运行中重新检测到已设置的磁盘时会尝试挂载。优先使用上次盘符，冲突时使用首个空闲盘符。Windows 仍可能提示授权。手动卸载后请等待程序检测到断开再重新接入。支持多个 APFS 分区同时只读挂载，每个分区使用独立盘符。切换分区、浏览 HFS+ 或重新检测不会卸载盘符。多个盘符时，托盘菜单按盘符分组，可打开、查看详情、单独卸载或卸载全部磁盘。退出和升级会卸载所有 MacPort 盘符。

## 组件与限制

- 目标系统为 Windows 7 SP1、8.1、10（x86/x64）及 Windows 11 x64，安装程序会检查系统位数。Windows 7 需要 SHA-2 驱动签名支持和根证书更新，建议先装齐系统更新。Windows 8.0 不支持 .NET Framework 4.8。尚未在 Windows 7 真机验证。仅 Full 包含 .NET Framework 4.8。两个版本均包含 [WinFsp 2.2](https://winfsp.dev/rel/)、7z.dll 和本机版 MacPortReader.exe。无需 WSL、Linux 或单独安装 7-Zip。卸载时保留系统共享依赖。
- Windows WMI 枚举非系统、非启动、在线的 GPT 磁盘，按分区类型选择 APFS 或 HFS+，不限制总线。内置数据盘也可能显示。起始偏移需 4 KiB 对齐。镜像应为原始分区，APFS 挂载使用 .apfs 扩展名。
- 仅支持 APFS 容器的第一个卷。reader 基于 [apfs-fuse](https://github.com/sgan81/apfs-fuse) 解析目录和文件，在本机 Windows 进程中工作。Bridge.cs 只向它提供分区范围内的按需只读块。密码通过标准输入管道传递，不向命令行或日志写入密码明文。解锁期间口令和密钥可能存在进程内存中。请勿在不可信环境中使用。
- Drive.cs 提供 WinFsp 文件系统。卷仅提供列目录、打开和读取操作。没有源盘写入接口。对压缩文件、链接、特殊文件、Windows 不兼容字符、大小写冲突目录、快照、时间戳、扩展属性和权限还原均有限制。遇到不兼容名字，整个目录可能无法列出。容量显示依据单卷分配量估算，不能代表容器准确剩余空间。
- 本版没有开机服务、写回、磁盘修复、异常拔盘恢复或写入驱动。APFS 的设备读取进程通过受限管道向普通会话提供分区数据，未做故障注入和长时间负载验证。后续应单独验证各 macOS 版本、大小文件、随机读取和断连。
- 空 APFS 卷已验证挂载、只读和卸载。HFS+ 合成测试镜像已验证目录、中文文件名、内容、分区偏移、拒绝覆盖和 SHA-256 不变。合成样本不应用于写入或一致性检查。

## 项目目录

| 目录 | 用途 |
| --- | --- |
| `src/MacPort/` | Windows 客户端、界面和语言资源 |
| `src/Reader/` | APFS 读取器及版本资源 |
| `installer/` | NSIS 向导、依赖下载和升级辅助程序源码 |
| `assets/`、`docs/` | 应用图标、协议和使用说明 |
| `scripts/`、`tests/` | 构建脚本、测试代码 |
| `third_party/` | 跟踪版本的第三方源码与许可 |
| `deps/`、`tests/fixtures/` | 本地依赖和测试镜像，不提交 |
| `build/` | 应用程序、辅助程序和测试结果，分别位于 bin、installer 和 tests 子目录 |
| `dist/` | 本地安装包和 SHA-256 清单 |
| `archive/` | 本地历史文件，当前版本构建不依赖此目录 |

## 从源码构建

仓库只保存项目源码、界面资源、测试脚本和文档。构建输出、第三方二进制文件及磁盘镜像留在本机。

### 构建环境

- 使用 64 位 Windows、.NET Framework 4.8、PowerShell 和 7-Zip。打包脚本默认从 `C:\Program Files\7-Zip\7z.exe` 调用 7-Zip。
- 在 Debian 或 WSL Debian 中安装 MinGW-w64 的 i686 和 x86_64 POSIX 交叉编译器及 binutils。读取器使用 C++17。请在项目根目录执行下方命令。
- 打包时在 Windows PATH 中提供 `makensis.exe`（NSIS 3 Unicode）和 `i686-w64-mingw32-gcc.exe`。未找到时脚本会使用本机 WSL Debian 中预置的工具目录，其他环境需调整 `scripts/package.ps1` 中的路径。

### 本地依赖

| 文件 | 来源 |
| --- | --- |
| `deps/x64/7z.dll` 和 `deps/x86/7z.dll` | [7-Zip](https://www.7-zip.org/) 26.06 的 x64 和 x86 版本 |
| `deps/winfsp-msil.dll` 和 `deps/winfsp.msi` | [WinFsp](https://github.com/winfsp/winfsp/releases) 2.2.26323 的托管组件和签名安装文件 |
| `deps/WinFsp-License.txt` 和 `deps/7-Zip-License.txt` | 对应版本的上游许可文件 |
| `deps/ndp48.exe` | [微软 .NET Framework 4.8 离线运行环境](https://go.microsoft.com/fwlink/?linkid=2088631)，SHA-256 应与 `installer/FetchRuntime.c` 一致 |

在 Debian 环境编译两个架构的读取器。

```bash
bash scripts/native.sh x86
bash scripts/native.sh x64
```

在 Windows PowerShell 中执行以下命令。只编译应用时执行前两行即可。打包脚本会校验依赖签名，检查每个架构的文件和版本内容，并在 dist 生成 SHA-256 清单。

```powershell
.\scripts\icon.ps1
.\scripts\build.ps1
.\scripts\package.ps1
```

### 测试

先安装 WinFsp。测试使用本地合成分区镜像，切勿使用个人数据盘。准备 64 MiB 的空白 APFS 分区镜像 `tests/fixtures/sample.apfs`，卷标为 `Studio`。HFS+ 目录测试使用 `tests/fixtures/files.hfs`，可参考 `tests/fixture.py` 和 `tests/Test.cs` 的布局与内容要求。生成脚本依赖特定的空白 HFS+ 镜像布局，镜像未随仓库提供。

执行 `.\scripts\test.ps1` 检查 x86 和 x64 的目录读取、托盘、双盘挂载及卸载。打包生成辅助程序后，执行 `.\tests\Upgrade.ps1` 检查升级退出。测试需要至少两个空闲盘符。

## 许可

Copyright © 2026 TreeDeep。自 0.6.2 起，MacPort 自有代码和项目自有材料（包括 Windows 客户端、MacPortReader、安装程序和构建脚本）采用 [GNU 通用公共许可证第 3 版](LICENSE)（仅限第 3 版，**GPL-3.0-only**）。您可以依照该许可使用、修改和再分发 MacPort，包括收费分发。在适用法律允许的范围内，本软件不提供担保。

[0.6.3 对应源码与构建脚本](https://github.com/treedeepc/MacPort/tree/v0.6.3) · [安装许可说明](docs/EULA.txt)

### 第三方组件

各组件保留原有许可。在线分发二进制版本时，请在下载处同时提供等效的完整对应源码获取方式，不另收源码费用。请保留适用的许可声明，并提供构建该版本所需的修改。

- [apfs-fuse](https://github.com/sgan81/apfs-fuse/tree/66b86bd525e8cb90f9012543be89b1f092b75cf3) 适用其[许可文件](third_party/apfs-fuse/LICENSE)和各源码文件中的声明。Windows 构建适配见 [native.sh](scripts/native.sh)。
- [WinFsp - Windows File System Proxy](https://github.com/winfsp/winfsp), Copyright (C) Bill Zissimopoulos。[WinFsp 2.2 源码](https://github.com/winfsp/winfsp/tree/v2.2) · [GPLv3 和附条件的 FLOSS 例外](docs/licenses/WinFsp-License.txt)。
- MacPort 使用 [7-Zip](https://www.7-zip.org/) 的 7z.dll，主要采用 [GNU LGPL](docs/licenses/LGPL-2.1.txt)，部分代码适用 [BSD 和 unRAR 条款](docs/licenses/7-Zip-License.txt)。[7-Zip 26.06 源码](https://github.com/ip7z/7zip/tree/26.06)。
- Microsoft .NET Framework 4.8 适用微软的许可条款。轻量版按需下载，完整版包含离线安装程序。
