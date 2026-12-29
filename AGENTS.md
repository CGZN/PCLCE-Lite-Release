# AGENTS.md

本文件面向在本仓库工作的**第三方开发者**与**生成式 AI 编码 Agent**。
代码位置、模块职责与不可破坏的行为约定见 [CODE_MAP.md](CODE_MAP.md)；本文件只讲「怎么干活」，两份文档内容不重复。

## 1. 这是什么项目

PCLCE Lite 是 [PCL Community Edition](https://github.com/PCL-Community/PCL-CE) 的 **Windows 专用 Fork**。

- 目标平台：**仅 Windows x64**，对外提供框架依赖版与自带运行时便携版两个包；不提供 Linux / macOS / ARM64 构建。
- 界面：Avalonia `12.2.2`（Fluent 主题）；界面设计基线固定在 Windows 11 时代的思路，**桌面 UI 的整体换代不跟进**。
- 与上游的关系：上游 [PCL-Community/PCL-CE](https://github.com/PCL-Community/PCL-CE) 是只读参考，其提交**默认不合并**，只按白名单挑选安全修复与本分支依赖模块的缺陷修复（清单见 CODE_MAP.md §5.4）。
- 本仓库是**发布用源码快照**：`main` 分支保存当前发布版本的完整源码、`README.md`（简中 / English / 繁中）、`CHANGELOG.md` 与本文件、CODE_MAP.md。仓库内**不含**维护者的内部计划文档与 GitHub Actions 工作流，这是有意为之。

## 2. 环境与常用命令

- Windows x64 + .NET SDK `11.0.x`；项目目标框架固定为 `net10.0`，**不要因为 SDK 升级而改目标框架**。
- 若本机代理拦截 NuGet，先清代理变量：

```powershell
$env:NO_PROXY='api.nuget.org,*.nuget.org,nuget.org'
$env:HTTPS_PROXY=''; $env:HTTP_PROXY=''; $env:ALL_PROXY=''
```

在仓库根目录执行：

```powershell
# 还原
dotnet restore 'PCL Community Edition.slnx'

# 构建（基线：0 错误、148 警告）
dotnet build 'PCL Community Edition.slnx' -c Beta -p:Platform=x64 --no-incremental -v:m

# 测试（基线：501 通过 / 2 跳过 / 0 失败）
dotnet test 'PCL.Core.Test/PCL.Core.Test.csproj' -c CI -p:Platform=AnyCPU --nologo

# 依赖漏洞审计（含传递依赖）
dotnet list 'PCL Community Edition.slnx' package --vulnerable --include-transitive --format json

# 发布双包（对外发布用 Release 配置）
dotnet publish 'PCL.Launcher/PCL.Launcher.csproj' -c Release -r win-x64 -p:Platform=x64 --no-self-contained -o dist/win-x64
dotnet publish 'PCL.Launcher/PCL.Launcher.csproj' -c Release -r win-x64 -p:Platform=x64 --self-contained true -o dist/win-x64-portable
```

- `scripts/` 下的 `publish.sh`、`verify-artifact.sh`、`audit-packages.sh`、`deadcode-scan.sh` 是 Bash 脚本，在 Windows 上需经 Git Bash 执行。
- 产物校验：发布后不得残留 `*.pdb`，也不得残留运行日志（`PCL/Log`）。

## 3. 贡献与提交规矩

1. **一次只做一个工作包**（一个缺陷或一项功能）：改代码 → 递增版本号 → 提交 → 更新 `CHANGELOG.md`。
2. **版本号同步四处**：`PCL.Launcher/PCL.Launcher.csproj` 的 `Version` / `AssemblyVersion` / `FileVersion` / `InformationalVersion`，以及 `PCL.Launcher/Resources/metadata.json` 的 `version.base`。`metadata.json` 不含递增代号字段，且由 `MetadataConsistencyTest` 自动校验。
3. **语言键只补四个完整语言包**：`zh-CN`、`zh-TW`、`en-US`、`en-GB`（在 `PCL.Localization/Languages/`）。新增或改动语言键必须四包齐全；`es-ES` / `fr-FR` / `ja-JP` 是部分翻译包，不强制补齐。
4. **提交信息**：Conventional Commits（`<type>(scope): <subject>`），单行不超过 100 字符；AI 参与的提交在末尾加模型后缀 `[<模型名>]`（例如 `[MiniMax-M3.1-Flash]`）。
5. **依赖有钉死项**（Avalonia 系列、Roslyn 等，见 CODE_MAP.md §5.3），未获明确确认不得升级大版本；其余依赖升级前先跑构建 + 测试 + 漏洞审计。
6. **上游提交默认不合并**，只按 CODE_MAP.md §5.4 的白名单与永久不合并清单处理。
7. **临时插桩必须回退**：调试输出、探针代码、临时日志在提交前一律移除；生产代码不得留调试开关。
8. **改动落点**：界面与视图模型放 `PCL.Launcher`，业务逻辑放 `PCL.Launcher.Core`，跨端通用放 `PCL.Core`，Windows 专属实现放 `PCL.Platform`；不得破坏 `ArchitectureTest` 守护的依赖方向。
9. **验证顺序**：先 `build -c Beta`（期望 0 错误），再 `test -c CI`（期望 501 通过 / 2 跳过 / 0 失败），再 `package --vulnerable`（期望无告警）。改了 UI 行为还要按 CODE_MAP.md §5 的提示做手工回归。
10. **`CHANGELOG.md` 只写面向用户的简短变化**，不记录文件名、类名、配置键、命令参数等技术细节；每条小节标题为 `## X.Y.Z — YYYY-MM-DD`，最新版本在最上方。

## 4. 文件与编码

- 行尾：仓库 `.gitattributes` 为 `text=auto`，Windows 上检出为 CRLF。**改文件时保留原行尾**，不要整文件重写导致大面积 diff。
- BOM：部分文件带 BOM（例如 `PCL.Launcher/UI/Controls/Feedback/LaunchFonts.cs`），不要随手增删 BOM。
- 不要提交 `bin/`、`obj/`、`dist/`、运行日志（`PCL/Log`）与本地产物。
- 新增文件保持与所在目录一致的缩进与命名风格（本仓库使用 4 空格缩进、`PascalCase` 类型名、`camelCase` 成员名）。

## 5. 明确禁止

- 提交 `bin/`、`obj/`、`dist/`、日志等构建产物。
- 擅自升级 Avalonia / Roslyn 等钉死依赖的大版本。
- 引入跨平台适配代码或改变「仅 Windows」的定位。
- 把内部计划文档、CI 工作流或本机临时文件带入本仓库。
- 在生产代码里留下调试输出、临时探针或注释掉的死代码。
