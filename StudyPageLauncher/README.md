# 自习课自动打开学习页（ClassIsland 插件）

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

当 ClassIsland 进入**自习课**，或到达设定的**固定时间点**时，自动用 Edge/Chrome 以**全屏**方式打开指定网址（默认 `https://tudouzhuzibing.cn/study/?pjzx&dark`）。

> 本项目不是 ClassIsland 官方项目，仅为社区插件。

## 触发条件（在插件设置页配置）

- **科目触发**：ClassIsland 当前正在上的科目名包含“匹配科目”中的任意关键词（默认：`自习`），且处于上课状态时打开；离开该科目时按开关自动关闭页面。
- **固定时间点**：每天到达列表中的时间（格式 `HH:mm`，可添加多个）时打开页面；每个时间点每天只打开一次，不受课程变化影响。

## 全屏方式

| 模式 | 效果 |
| --- | --- |
| 应用全屏（默认） | `msedge.exe --app=<网址> --start-fullscreen`，无地址栏、全屏显示；可用 Alt+F4 关闭 |
| Kiosk 全屏 | `msedge.exe --kiosk <网址>`，Kiosk 全屏；可用 Alt+F4 关闭 |

- 自动检测 `msedge.exe` / `chrome.exe`（常见安装路径 + 注册表 App Paths），也可以在设置页手动填写完整路径。
- 使用独立的浏览器配置目录 `<插件配置目录>\BrowserProfile`，不会影响你平时用的浏览器，关闭时只关闭本插件打开的窗口。
- 若未找到 Edge/Chrome，会在插件日志中提示，不会影响 ClassIsland。

## 设置页选项

- 启用自动打开
- 目标网址（默认 `https://tudouzhuzibing.cn/study/?pjzx&dark`）
- 匹配科目列表（可增删）
- 固定时间点列表（可增删，HH:mm）
- 离开匹配科目时自动关闭页面
- 全屏方式（应用全屏 / Kiosk 全屏）
- 浏览器路径（留空自动检测）
- “立即打开（全屏）” / “关闭页面”测试按钮

![设置页截图](界面截图.png)

## 安装

1. 打开 ClassIsland → 设置 → 插件 → 从本地安装。
2. 选择 `StudyPageLauncher.cipx`，重启 ClassIsland。
3. 进入 设置 → 自习课自动打开学习页，按需配置。

插件日志：`<ClassIsland 数据目录>\Config\Plugins\icc.study-page-launcher\study-page-launcher.log`

## 运行环境

- ClassIsland 2.1.0.0（net8.0 + Avalonia 11）
- Windows 10/11，已安装 Microsoft Edge 或 Google Chrome

## 已实测验证（ClassIsland 2.1.0.0 + Edge）

- ✅ 插件被 ClassIsland 正常加载，设置页可打开、可交互
- ✅ 固定时间点触发：到达设定时间时自动启动 Edge，传入参数为 `--app=<网址> --start-fullscreen --user-data-dir=<独立配置目录>`
- ✅ 科目触发：课表处于“自习”课时自动打开（日志记录“进入匹配科目”）
- ✅ 离开科目时自动关闭：下课后自动关闭 Edge（打开时窗口尺寸与屏幕一致，全屏显示）
- ✅ 防重复：同一科目时段不会重复打开，同一固定时间点每天只触发一次
- ✅ 残留清理：若 ClassIsland 被强行结束而浏览器仍在，下次启动会自动清理残留的浏览器进程
- ✅ 不影响日常浏览器：使用独立配置目录，关闭时只关闭本插件打开的窗口

## 从源码构建

前置条件：Windows 10/11、PowerShell 5.1+、.NET SDK（8.0 或更高，推荐 .NET 10 SDK；需要能还原 `ClassIsland.PluginSdk 2.1.0.0`）。

```powershell
git clone https://github.com/Tudouzhuzibing/classisland-study-page-launcher.git
cd classisland-study-page-launcher
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

- 如果 `dotnet` 不在 PATH 中，可设置 `$env:DOTNET = 'C:\Program Files\dotnet\dotnet.exe'`。
- 产物：`dist\StudyPageLauncher.cipx`（ClassIsland 插件包）。

## 目录结构

```
.
├── StudyPageLauncher/
│   ├── StudyPageLauncher.csproj
│   ├── manifest.yml             # 插件 id: icc.study-page-launcher
│   ├── Plugin.cs
│   ├── Models/PluginSettings.cs
│   ├── Services/BrowserLauncher.cs
│   ├── Services/StudyPageService.cs
│   ├── Views/SettingsPage.cs
│   ├── README.md
│   └── icon.png
├── build.ps1                    # 一键构建 + 打包
├── 界面截图.png
└── LICENSE
```

## 实现说明

- **科目触发**：每秒读取 `ILessonsService.CurrentState` 与 `CurrentSubject.Name`；进入匹配科目时打开，离开时按 `CloseWhenSubjectEnds` 关闭。用状态边沿检测避免同一节课重复打开。
- **固定时间点**：`DispatcherTimer` 每秒检查 `HH:mm`，用 `日期 + 时间点` 作为去重键，每个时间点每天只触发一次；在设定分钟内的任意秒启动都会触发。
- **浏览器启动**：`BrowserLauncher` 通过 `ProcessStartInfo.ArgumentList` 传递参数（正确保留 URL 中的 `&`），使用 `--user-data-dir` 指向插件配置目录下的 `BrowserProfile`，因此不会影响日常浏览器，也便于只关闭本插件打开的窗口。
- **残留清理**：启动浏览器后把 `PID + 进程启动时间` 写入 `browser.pid`；若 ClassIsland 被强杀导致浏览器残留，下次插件启动时会校验并结束该进程，避免多个全屏窗口堆叠。
- **退出时**：ClassIsland 正常退出（`AppStopping`）会停止计时器并关闭本插件打开的浏览器。

## 许可证

本项目原创代码采用 [MIT License](LICENSE)。ClassIsland、Microsoft Edge、Google Chrome 等名称与商标归其各自所有者所有。
