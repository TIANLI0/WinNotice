# WinNotice

**[下载 Windows x64 安装包](https://github.com/TIANLI0/WinNotice/releases/latest/download/WinNotice-Setup-x64.exe)** · [版本说明与 SHA-256](https://github.com/TIANLI0/WinNotice/releases/latest) · [安装说明](docs/setup.md)

Windows 11 上的两个独立 [Windhawk](https://windhawk.net/) 模组。全屏游戏时，通知在屏幕顶部逐条出现，鼠标和键盘继续交给游戏。回到桌面后，Windows 保留原生通知，中文验证码也可以用系统按钮复制。

![全屏游戏中连续收到七条模拟通知，最多同时显示三条，其余依次补位](docs/media/stack.gif)

[查看 9 条通知的完整录屏](docs/media/fullscreen.mp4) · [构建与安装](docs/setup.md) · [兼容性与测试](docs/testing.md)

## 全屏游戏通知

[game-notices-cn 3.0.1](mods/game-notices-cn.wh.cpp) 搭配 [GameNoticesUI](GameNoticesUI)，使用 WinUI 3 桌面亚克力、系统圆角和应用图标。

- **只在全屏游戏中出现。** 前台窗口须匹配游戏名单，且客户区覆盖所在显示器。普通桌面、窗口化游戏和未列入游戏名单的全屏应用沿用系统横幅。
- **每条单独计时。** 同时显示最多三条，默认每条停留 3.5 秒。上方通知消失后，其余平滑上移。排队期间不占用显示时间。
- **按内容调整。** 短句收窄，长正文最多两行。不同高度的卡片可以混排。窗口不激活，鼠标点击穿透。
- **控制游戏中的隐私。** 验证码可以只显示提醒、只显示数字、显示原文或整条隐藏。直播时也可以只显示应用名。这些选项不改变通知中心的原始内容。

<details>
<summary>查看浅色和深色效果</summary>

![浅色模式的三条通知](docs/media/adaptive-light.png)

![深色模式下的短消息和超长消息](docs/media/adaptive-dark.png)

</details>

## 原生通知中文验证码

[native-toast-zh 1.2.0](mods/native-toast-zh.wh.cpp) 为 Windows 通知识别器补充常见中文句式。标题、正文和原有操作保持原样。系统显示复制按钮，点击后由系统完成复制。模组不读取或写入剪贴板。

![带有 Windows 自带复制按钮的中文模拟通知](docs/media/native-copy.png)

> [!IMPORTANT]
> 中文识别依赖特定版本的 Windows 内部组件。仅在文件和内存版本、词表都匹配时加载。其他版本会跳过这个模组，全屏通知仍可单独使用。详见[兼容范围](docs/testing.md#中文识别兼容范围)。

## 快速开始

在 Windows 11 24H2 或更新的 x64 系统上，先安装 [Windhawk](https://windhawk.net/) 1.7.3 正式版。打开 [WinNotice-Setup-x64.exe](https://github.com/TIANLI0/WinNotice/releases/latest/download/WinNotice-Setup-x64.exe)，选择「安装两个模组」并确认管理员权限。安装包内含 WinUI 浮层和运行库，已有模组和设置会保留。

如果中文识别组件不匹配，按钮会显示「安装游戏通知」。已单独安装游戏模组 3.0.1 或使用便携版 Windhawk 的用户可选择「仅安装浮层组件」。组件独立安装到 `%ProgramFiles%\WinNotice\GameNoticesUI`。安装包尚未签名，请核对发布页上的 SHA-256。重新打开同一版本安装包可卸载。

如果使用过 1.0.0 安装包，请先记下自定义设置，并用[旧版安装包](https://github.com/TIANLI0/WinNotice/releases/tag/v1.0.0)卸载，再安装新版。其他手动安装的用户可参考[更新说明](docs/setup.md#更新与停用)。

两个模组已分别提交到 Windhawk 官方仓库，进度见[全屏游戏通知 #9288](https://github.com/ramensoftware/windhawk-mods/pull/9288) 和[中文验证码 #9287](https://github.com/ramensoftware/windhawk-mods/pull/9287)。

### 从源码构建

需要 PowerShell 7.3+ 和 .NET 10 SDK。手动部署及打包步骤见[构建与安装](docs/setup.md)。

```powershell
git clone https://github.com/TIANLI0/WinNotice.git
Set-Location WinNotice
.\build.ps1
```

只需检查本机兼容性和规则时，运行 `.\build.ps1 -TestOnly`。构建脚本不会安装模组或写入系统设置。

## 数据与限制

全屏模组在匹配的游戏位于前台时，只读查询本地 Windows 通知库中新到达的消息，再通过匿名管道交给本机浮层。切走后清空显示队列。中文识别模组在系统通知进程内工作。两个模组均不上传消息，也不将正文写入诊断日志。

通知来源应使用 Windows 系统通知。应用自行绘制的弹窗、受保护画面和独占全屏可能无法覆盖。游戏建议使用无边框全屏。演示中的应用名、图标用于展示来源识别，所有消息及验证码均为虚构样例。

## 来源与许可

全屏模组基于 [Wheatlay 的 Compact Notifications 1.2](https://windhawk.net/mods/compact-notifications) 改写。横幅检测参考了 nikitor32 和 m417z 的工作，来源保留在[源码头部](mods/game-notices-cn.wh.cpp)。代码按 [GPL-3.0](LICENSE) 发布。演示中出现的第三方应用图标和商标归各自权利人所有。
