# 构建与安装

## 使用安装包

1. 准备 Windows 11 24H2 或更新的 x64 系统，以及 [Windhawk](https://windhawk.net/) 1.7.3 正式安装版。可自定义程序安装目录，需保留标准数据目录和注册表位置。
2. 在 [GitHub Releases](https://github.com/TIANLI0/WinNotice/releases/latest) 下载 `WinNotice-Setup-x64.exe` 和 `SHA256SUMS.txt`。安装包未签名。在下载文件夹打开 PowerShell，运行 `Get-FileHash .\WinNotice-Setup-x64.exe -Algorithm SHA256`，确认结果与校验文件一致。
3. 双击安装包，选择「安装两个模组」并确认管理员权限。若[中文组件不兼容](testing.md#中文识别兼容范围)，可选择「安装游戏通知」。浮层自带运行库。安装程序不下载依赖，不会修改全局注入策略。安装本地模组后会尝试重启 Windhawk。
4. 在 Windhawk 的「已安装」页查看模组。如果全屏游戏未触发提示，在游戏通知设置中补充游戏主进程名，并检查系统的请勿打扰和应用横幅设置。

安装包添加的是本地模组。检测到同名本地或模组库版本时会跳过，不覆盖已有的设置或源码。已自行安装游戏模组 3.0.1、只缺少配套文件时，使用「仅安装浮层组件」。此选项也适用于 Windhawk 便携版，在 `%ProgramFiles%\WinNotice\GameNoticesUI` 安装完整浮层，不写 Windhawk 的目录或注册表，不重启服务。已有浮层目录会保留。不建议同时启用同一模组的两个副本。

**卸载** 先退出全屏游戏，重新打开同版本安装包并选择「卸载」。安装程序会删除本版安装的模组及其设置，保留手动修改过的源码和 DLL、其他模组、原有文件以及仍被其他版本使用的浮层。若提示文件占用，重新登录后再运行卸载。手动安装的模组仍由 Windhawk 管理。

## 从源码构建所需的环境

两个模组可以分别安装。只需要桌面中文验证码时，可以跳过 WinUI 组件的构建和复制。

| 组件 | 用途 |
| --- | --- |
| Windows 11 x64 | 运行环境 |
| [Windhawk](https://windhawk.net/) | 加载模组。构建脚本使用它自带的编译器和 x64 引擎库，已在 1.7.3 验证 |
| PowerShell 7.3 或更高 | 运行构建和独立测试 |
| [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) | 构建 WinUI 浮层 |
| [Windows App SDK](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads/) | 浮层项目使用 Microsoft.WindowsAppSDK 2.5.1。目标机需具有兼容的 x64 Windows App Runtime 和 .NET 10 运行时 |

## 构建

在仓库根目录打开 64 位 PowerShell。构建脚本从 Windhawk 服务路径定位安装目录。便携版或自定义目录可以传入实际路径。

```powershell
# 仅编译并运行本机测试
.\build.ps1 -TestOnly

# 编译、测试并生成浮层与本机适配的模组 DLL
.\build.ps1

# 示例，显式指定 Windhawk 路径与引擎版本
.\build.ps1 -Windhawk 'C:\Program Files\Windhawk' -EngineVersion '1.7.3'
```

默认输出到 `build`。测试程序使用固定样例。遇到不匹配的 Windows 识别组件时，脚本跳过中文识别扩展。请以本轮构建日志为准，切勿使用其他 Windows 版本留下的旧 DLL。

### 生成离线安装包

在已验证的 Windows 识别组件和 Windhawk 1.7.3 正式安装版环境中运行 `.\package.ps1`。脚本重新构建两个模组和自包含 WinUI 浮层，使用系统 .NET Framework 4.8 编译器生成安装包，校验内嵌文件并运行[安装测试](testing.md#安装包测试)。成功后在 `build\release` 下生成 EXE 和 `SHA256SUMS.txt`。发布安装包需要两个模组都通过构建。

以下为手动安装方式。已使用安装包的用户可以直接查看[游戏设置](#设置)。

## 全屏游戏通知

1. 使用「仅安装浮层组件」，或完整构建后将 `build\GameNoticesUI` 文件夹复制到 `%ProgramFiles%\WinNotice\`。受保护目录需要管理员权限。手动部署时，运行 `.\build.ps1 -SelfContained` 可一并打包运行库。
2. 确认能找到 `%ProgramFiles%\WinNotice\GameNoticesUI\GameNoticesUI.exe`。同目录应包含 `GameNoticesUI.pri`、两份 XBF 和其他依赖。浮层由模组按需启动，直接双击程序会退出。
3. 在 Windhawk 中[创建本地模组](https://github.com/ramensoftware/windhawk/wiki/Creating-a-new-mod)，把编辑器的示例内容完整替换为 [game-notices-cn.wh.cpp](../mods/game-notices-cn.wh.cpp)。使用侧栏的编译按钮，或按 [Ctrl+B](https://github.com/ramensoftware/windhawk/wiki/Editing-mode-guidelines)，确认模组启用。由 Windhawk 管理 DLL 和设置。

若使用进程白名单，允许模组在 `explorer.exe` 和 `ShellExperienceHost.exe` 中工作即可。无需向游戏进程注入。不要与其他替换同一系统横幅的模组同时启用。

### 设置

| 选项 | 默认值 | 调整方式 |
| --- | --- | --- |
| 顶部提示 | 仅全屏游戏 | 可切回所有场景都使用原生通知 |
| 每条时长 | 3500 毫秒 | 1500 至 10000 毫秒 |
| 顶部距离 | 26 个逻辑像素 | 0 至 240，可避开比分和地图 |
| 最大宽度 | 560 个逻辑像素 | 320 至 880，短句按内容收窄 |
| 游戏中的验证码 | 只提示收到验证码 | 可选择数字、原文或整条隐藏 |
| 只显示应用名 | 关闭 | 直播时隐藏标题和正文 |
| 游戏名单 | 使用 Windows 游戏记录 | 手动添加游戏进程名，用竖线分隔，例如 `MyGame.exe|Example.exe` |

显示规则会识别中文和英文关键词，可能误判或漏判。直播、共享屏幕等场景建议开启「只显示应用名」。按 Win + N 可以查看系统保留的通知。

## 原生通知中文验证码

1. 建议先运行 `.\build.ps1 -TestOnly`，查看本机原生识别器是否匹配。如果提示跳过，不要尝试绕过版本检查。
2. 单独创建另一个本地模组，完整粘贴 [native-toast-zh.wh.cpp](../mods/native-toast-zh.wh.cpp)，编译并启用。该模组只需要 `ShellExperienceHost.exe`，不依赖 WinUI 浮层。
3. 「仅测试」开关默认关闭。开启后，只有包含“本机模拟”的消息才会应用中文规则。可用自有应用发送虚构消息测试，例如“【本机模拟】您的验证码是 045690。”。

## 更新与停用

**从安装包 1.0.0 升级** 请先记下自定义设置，用 [1.0.0 安装包](https://github.com/TIANLI0/WinNotice/releases/tag/v1.0.0) 卸载旧版，再用 1.0.1 安装。旧版本的浮层目录不同。安装包会保留已存在的同名模组，直接重复安装不会替换旧版。

**手动安装的游戏模组** 先用 1.0.1 的「仅安装浮层组件」部署新目录，再在原有 Windhawk 编辑器里将游戏模组更新到 3.0.1。中文识别模组版本未变。

更新前先在 Windhawk 中关闭对应模组，等浮层退出后再替换组件并重新编译。若要恢复原有行为，在 Windhawk 关闭两个模组即可。卸载游戏模组后，可清理自己复制的 `GameNoticesUI` 文件夹，保留其他 Windhawk 文件。
