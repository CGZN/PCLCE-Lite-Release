# CODE_MAP.md

本文件是本仓库的**代码地图**与**重要注意事项**：哪里有什么、改动落在哪、哪些行为约定不能破坏。
「怎么干活」的流程与命令见 [AGENTS.md](AGENTS.md)，本文件不重复。

## 1. 解决方案组成

解决方案文件：`PCL Community Edition.slnx`。文件数为受跟踪文件数。

| 项目 | 职责 | 文件数 |
|---|---|---|
| `PCL.Core` | 配置、日志、网络、IO/缓存、Minecraft 数据模型、UI 抽象与主题计算 | 371 |
| `PCL.Core.UI` | Avalonia 适配层：主题后端、动画服务、本地化、通知、剪贴板、窗口宿主 | 70 |
| `PCL.Core.SourceGenerators` | Roslyn 源生成器（作为 Analyzer 注入 `PCL.Core` 与 `PCL.Launcher`） | 10 |
| `PCL.Launcher` | 界面层：Views / ViewModels / 自造控件 / 主题与诊断 | 555 |
| `PCL.Launcher.Core` | 业务层：下载、安装、启动、安全检查、版本同步、崩溃分析 | 179 |
| `PCL.Localization` | 语言包（`Languages/*.axaml`） | 9 |
| `PCL.Platform` | Windows 平台实现（平台抽象接口在 `PCL.Core`） | 30 |
| `PCL.Core.Test` | MSTest 用例与架构测试 | 105 |

## 2. 依赖方向

```mermaid
flowchart TD
    L["PCL.Launcher<br/>Views / ViewModels / Composition"] --> LC["PCL.Launcher.Core<br/>启动 · 下载 · 安装 · 安全检查 · 版本同步"]
    L --> CUI["PCL.Core.UI<br/>UI 抽象与 Avalonia 适配"]
    L --> PL["PCL.Platform<br/>Windows 平台实现"]
    LC --> CORE["PCL.Core<br/>配置 · 日志 · 网络 · Minecraft 模型"]
    CUI --> CORE
    PL --> CORE
    LOC["PCL.Localization"] --> L
    SG["PCL.Core.SourceGenerators"] -.Analyzer.-> CORE
    SG -.Analyzer.-> L
    TEST["PCL.Core.Test"] --> L
    TEST --> LC
    TEST --> CORE
```

方向由 `PCL.Core.Test/ArchitectureTest.cs` 守护：业务程序集不得引用 WPF；`PCL.Core` 不得引用 `PCL.Core.UI` / `PCL.Platform` / Avalonia；`PCL.Core.UI` 不得引用 `PCL.Platform`。**新增代码不得破坏这些边界**，否则测试直接失败。

## 3. 目录地图

### `PCL.Core`（跨端通用内核）

| 目录 | 内容 |
|---|---|
| `App/` | 应用级单例与全局状态（配置、版本、启动流程入口） |
| `IO/` | 文件存储、缓存、压缩与持久化 |
| `Logging/` | 日志基础设施（log4j 接入与配置优先级） |
| `Minecraft/` | 版本模型、版本目录结构、加载器与资源定位 |
| `Platform/` | 平台能力抽象接口（Windows 实现见 `PCL.Platform`） |
| `UI/` | 与具体 UI 框架解耦的抽象：`Theme/`（色板与主题色计算，`LabColor.cs`）、`Dialogs/`、`Hints/`、`Threading/` |
| `Utils/` | 通用工具 |

### `PCL.Core.UI`（Avalonia 适配层）

- `Theming/ThemeBackend.cs`：切换主题时写入主题色资源；`SystemThemeProvider.cs`：跟随系统深浅色。
- `Animation/`：动画服务、值处理器、缓动、逐帧泵（`UiFramePump`）。
- `Localization/`、`Notifications/`、`Clipboard/`、`Dialogs/`、`Hosting/`、`Resources/`。

### `PCL.Launcher.Core`（业务层）

| 目录 | 内容 |
|---|---|
| `Download/` | 加载器与游戏下载（`Forge.cs`、`NeoForgeCleanroom.cs`、`OptiFine.cs`） |
| `Install/` | 安装管线（`McInstallPipeline.cs`）、版本文件同步 / 修复 / 备份 |
| `Launch/` | 启动流程、启动参数、预热与超时 |
| `Comp/`、`CompDependency/` | 组件依赖解析；`Comp/Database.cs` 读取模组检索数据 |
| `LocalComp/` | 本地组件校验（`LocalFileMetadata.cs`） |
| `SecurityDetection` 相关 | 安全检查与原生库修补判定 |
| `CrashAnalysis/` | 崩溃日志分析 |
| `Modpack/`、`Minecraft/`、`Announcement/`、`Network/`、`Watcher/`、`Ui/`、`Xaml/`、`Event/`、`Loading/` | 整合包、实例、公告、网络、文件监听、界面桥接、动态 XAML 等 |

### `PCL.Launcher`（界面层）

- `Views/Pages/`：按分区组织 `Download`、`Setup`、`Instance`、`Launch`、`Select`、`Log`、`Speed`、`Tools`、`Help`，页面为 `Page*.axaml` + 同名 `.axaml.cs`。
- `ViewModels/`：`Download`、`Instance`、`Launch`、`Setup`、`Pages`。
- `UI/`：自造控件（`Controls`）、样式（`Styles`）、主题（`Theming`）、崩溃界面（`Crash`）、安装界面（`Install`）、诊断（`Diagnostics`）、动态 XAML（`Xaml`）等。
- `Composition/`：组合根与模块装配；`Program.cs` → `App.axaml.cs` 为进程入口。
- `Resources/metadata.json`：版本与许可清单；`Resources/mcmod.buf`：MC 百科模组检索数据（与上游 `dev` 分支保持同步）。

### `PCL.Localization`

`Languages/` 下 7 个包：完整包 `zh-CN`、`zh-TW`、`en-US`、`en-GB`；部分包 `es-ES`、`fr-FR`、`ja-JP`。键格式 `sys:String x:Key="…"`，取值通过 `LocExtension` 绑定。

### `PCL.Platform`（Windows 实现）

`Windows/` 下按能力拆分：`WindowsFontProvider`、`WindowsJavaPlatformInfo`、`WindowsGpuPreferenceService`、`WindowsKeyProtectorFactory`、`WindowsLaunchScriptService`、`WindowsMinecraftPlatformRules`、`WindowsPlatformPathService`、`WindowsProcessCleanupService`、`WindowsShellLauncher`、`WindowsShortcutService`、`WindowsSystemProxyProvider`、`WindowsWindowInterop` 等；`Shared/` 为跨平台占位实现。

### `PCL.Core.Test`

按被测领域分目录（`Animation`、`Caching`、`Download`、`Encryption`、`Instance`、`Logging`、`Minecraft`、`Navigation`、`Security`、`UI` …），`Architecture/` 放架构边界测试。

## 4. 关键流程落点

| 流程 | 主要位置 |
|---|---|
| 进程启动与模块装配 | `PCL.Launcher/Program.cs`、`App.axaml.cs`、`Composition/` |
| 安装 | `PCL.Launcher.Core/Install/McInstallPipeline.cs` |
| 加载器下载与版本选择 | `PCL.Launcher.Core/Download/`、`PCL.Launcher/Views/Pages/Download/PageDownloadLoaderPage.cs` |
| 启动游戏 | `PCL.Launcher.Core/Launch/` |
| 版本文件同步 / 修复 / 备份 | `PCL.Launcher.Core/Install/VersionJsonSync.cs`、`VersionJsonRepair.cs`、`VersionJsonBackup.cs` |
| 原生库与安全检查 | `PCL.Launcher.Core/LocalComp/`、安全检查相关类 |
| 崩溃分析 | `PCL.Launcher.Core/CrashAnalysis/` |
| 主题与主题色 | `PCL.Core/UI/Theme/LabColor.cs`、`PCL.Core.UI/Theming/ThemeBackend.cs` |
| 字体选择与字体链 | `PCL.Launcher/UI/Controls/Feedback/FontSelector.cs`、`PCL.Launcher/UI/Controls/Feedback/LaunchFonts.cs`（字体链构建与规范族名解析） |
| 模组检索数据 | `PCL.Launcher/Resources/mcmod.buf`（`PCL.Launcher.Core/Comp/Database.cs` 读取） |

## 5. 重要注意事项

### 5.1 行为不变量（改动不得破坏）

1. 安全检查永远不阻断启动，只提示。
2. log4j 配置有既定优先级，改配置加载顺序会改变日志去向。
3. 原生库覆盖只处理非本地库，且不跨 LWJGL 主版本替换 Java 绑定。
4. 版本文件同步只写四个字段（`clientVersion`、HMCL `patches`、`--fml.mcVersion`、加载器库坐标等），其余原样保留。
5. 加载器组合兼容性只提示不阻断，提示合并展示且不清空已选项。
6. 路径比较忽略大小写。
7. 共享常量单一来源，不在多处各写一份。
8. FreeType 修补只动单个库，不连带替换核心 Java 绑定。
9. 备份轮转保留 5 份。
10. 启动窗口没有进场动画。
11. 只支持 Windows。

### 5.2 Avalonia / UI 层的坑

- **Popup 是独立顶层窗口**：Windows 上 `Popup` 使用 `PopupRoot` 顶层窗口，其指针事件会沿逻辑树冒泡回主窗口；主窗口的边缘命中判定必须限定在客户区内，否则下拉层伸出窗口时会被误判为拖拽窗口边缘。
- **主题画刷是实例**：`ThemeBackend` 每次换主题都会写入**新的** `SolidColorBrush` 实例；界面里要跟随主题必须用 `{DynamicResource}` 或 `ContainerTheme.BindDynamic`，把画brush 在构造时解析成实例会导致主题切换后颜色不更新。
- **复合字体的链首要是规范族名**：Avalonia 复合字体分支要求 `glyphTypeface.FamilyName` 包含请求的族名，本地化名（如「仿宋」）会被丢弃并回落到默认字体；写入字体链时须用规范族名（`仿宋` → `FangSong`），配置里仍保存本地化显示名。
- **编译绑定默认开启**：`PCL.Launcher` 开启 `AvaloniaUseCompiledBindingsByDefault`，改绑定表达式要重新验证。
- `Avalonia.Markup.Xaml.Loader` 目前无代码引用，是待清理项。

### 5.3 依赖钉死项

| 包 | 版本 | 原因 |
|---|---|---|
| `Avalonia` 系列（`Avalonia`、`Avalonia.Desktop`、`Avalonia.Themes.Fluent`、`Avalonia.Fonts.Inter`、`Avalonia.Markup.Xaml.Loader`） | `12.2.2` | 界面基线；系列包必须同版本，混用会在运行期失败。高于 12 的大版本不强制跟进，可留在 12.x 长期支持版 |
| `Microsoft.CodeAnalysis.CSharp` | `5.12.0` | 不得高于 SDK 内置 Roslyn 版本 |
| `Wacton.Unicolour` | `9.0.0` | 主题色 Oklab / Oklch 转换与色域映射；只走 Oklab / Oklch 路径，不使用 CAM / ICC 相关能力 |
| `Microsoft.Extensions.*`（DI / Http / Logging 等） | `11.0.1` | 与 `net10.0` 目标框架配套 |

升级任一钉死项前，先跑构建 + 全量测试 + 依赖漏洞审计，并确认不会破坏 §5.1 与 §5.2。

### 5.4 上游策略

- 上游 `PCL-Community/PCL-CE` 的 `dev` 分支是只读参考；提交默认不合并。
- **白名单（可纳入倾向）**：安全修复；崩溃、数据损坏、启动失败与核心流程不可用类缺陷；依赖与 NuGet 安全更新；本分支实际依赖的模块（下载、安装、启动、加载器解析等）上的缺陷修复。
- **永久不合并清单**：上游 #4067（动画引擎等全部内容，仅允许测试项目改名）、#4087（`MyCard` 长卡片折叠动画）。
- **资源数据同步**：`PCL.Launcher/Resources/mcmod.buf`（MC 百科模组检索数据）跟随上游 `dev` 分支更新，同步后校验 Git blob 哈希与上游一致。

### 5.5 发布与产物

- 只发布 Windows x64 的两个包：框架依赖版与自带运行时便携版。
- 产物目录不得残留 `*.pdb`，也不得残留运行日志（`PCL/Log`）。
- 本机只有 `7zr.exe`（仅支持 7z 格式），手工打包用 `7zr.exe a -t7z -mx=9`；对外附件统一用 `.7z`。
- 本仓库（`main`）保存当前发布版本的完整源码 + 三份 `README.md` + `CHANGELOG.md` + 面向开发者的 `AGENTS.md` 与 `CODE_MAP.md`；**不含**内部计划文档、`build/` 与 `.github/workflows/`。
