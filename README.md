# WPSClickFlow（WPS 鼠标序列助手）

一款轻量级 Windows 桌面悬浮球工具（C# / WPF，.NET Framework 4.8，独立单文件仅约 90 KB），专为 **WPS 表格**（并可选支持 Microsoft Excel 或全局窗口）设计。支持自定义鼠标左键的连续点击动作序列、循环 / 非循环模式与多套常用方案。

## 核心功能

- **置顶悬浮球（不抢占窗口焦点）**
  - **左键单击**：快速切换 **启用 / 暂停**
  - **左键双击 / 右键点击**：打开自定义设置面板
  - **按住左键拖动**：自由移动位置并自动记忆
  - 球面实时显示进度环、当前步骤序号与动作名称，不同动作以颜色区分
- **自定义鼠标点击序列**
  - 支持无限步骤、上下调整顺序、自定义球面简称
  - 支持 **循环执行** 与 **非循环（执行完最后一步自动暂停并重置回第 1 步）**
  - 内置 10 种常用动作：
    - `正常鼠标`、`复制 (Ctrl+C)`、`粘贴 (Ctrl+V)`、`剪切 (Ctrl+X)`
    - `粘贴纯数值`（去除公式与格式，保留多格行列结构）
    - `清空内容 (Del)`、`撤销 (Ctrl+Z)`、`回车确认 (Enter)`
    - `自定义快捷键`（支持直接按键录制任意组合键）
    - `输入固定文本`（通过剪贴板安全填入文本并在完成后恢复原剪贴板）
- **多方案管理与自动保存**
  - 内置常用 WPS 制表方案，支持新建、复制、重命名、删除与一键切换
- **WPS 专属防误触与快捷控制**
  - 支持按生效范围过滤：`仅 WPS 生效` / `WPS 和 Excel 生效` / `全局所有软件生效`
  - 自动忽略本程序窗口、系统任务栏与目标窗口标题栏/缩放边框
  - 支持拖动框选多格后延迟触发，以及 `Ctrl`/`Alt`/`Shift` 辅助多选保护
  - 默认支持全局快捷键 `F8`（启用/暂停）与 `Esc`（重置回第 1 步，同时透传给 WPS），可在设置中关闭或重新录制
  - 可选开启“鼠标指针旁跟随小标签”

## 编译与运行

无需安装 Visual Studio 或额外 SDK，Windows 10 / 11 自带 `.NET Framework 4.8` 编译器即可一键编译：

```bat
build.bat
```

或使用 PowerShell：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

编译完成后会在项目根目录生成独立的 `WPSClickFlow.exe`，双击即可运行。

## 项目结构

```text
WPSClickFlow/
├── src/
│   ├── Program.cs             # 程序入口、单实例互斥与全局异常处理
│   ├── Models.cs              # 动作定义、方案数据模型与 JSON 配置存储
│   ├── NativeMethods.cs       # Win32 API 声明（低级钩子、SendInput、窗口查询）
│   ├── WindowDetector.cs      # WPS / Excel 窗口识别与非客户区防误触
│   ├── ActionExecutor.cs      # 快捷键解析、按键模拟、粘贴纯数值与固定文本执行
│   ├── InputHookManager.cs    # WH_MOUSE_LL / WH_KEYBOARD_LL 钩子与序列状态机
│   ├── FloatingBallWindow.cs  # WPF 置顶无焦点悬浮球窗口
│   ├── CursorBadgeWindow.cs   # 可选鼠标旁跟随提示标签
│   ├── SettingsWindow.cs      # 多方案与步骤自定义设置面板
│   └── TrayHelper.cs          # 系统托盘图标与快捷菜单
├── app.manifest               # Per-Monitor V2 DPI 感知清单
├── build.ps1                  # PowerShell 编译与图标生成脚本
└── build.bat                  # 一键编译批处理
```
