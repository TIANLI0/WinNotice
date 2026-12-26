# 构建与安装

两个模组可以分别安装。只需要桌面中文验证码时，可以跳过 WinUI 组件的构建和复制。

## 环境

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

## 全屏游戏通知

1. 完整构建后，找到 `build\GameNoticesUI`。把这个目录连同里面的全部文件复制到 Windhawk **64 位模组 DLL 所在目录**。标准安装的常见位置为 `%ProgramData%\Windhawk\Engine\Mods\64\GameNoticesUI`，具体位置以实际安装为准。受保护目录需要管理员权限。
2. 确认从模组 DLL 所在目录出发，可以找到 `GameNoticesUI\GameNoticesUI.exe`、`GameNoticesUI.pri` 和两份 XBF。浮层由模组按需启动，直接双击程序会退出。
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

更新前先在 Windhawk 中关闭对应模组，等浮层退出后再替换组件并重新编译。若要恢复原有行为，在 Windhawk 关闭两个模组即可。卸载游戏模组后，可清理自己复制的 `GameNoticesUI` 文件夹，保留其他 Windhawk 文件。
