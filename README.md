# PCLCE Lite

<div align="center">

**PCL Community Edition 的个人分支**

![Version](https://img.shields.io/badge/version-1.3.3-1171D1?style=for-the-badge)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D4?style=for-the-badge&logo=windows)

[下载](https://github.com/CGZN/PCLCE-Lite-Release/releases) |
[更新日志](CHANGELOG.md) |
[提交问题](https://github.com/CGZN/PCLCE-Lite-Release/issues) |
[源码](https://github.com/CGZN/PCLCE-Lite-Release) |
[上游 PCL CE](https://github.com/PCL-Community/PCL-CE) |
[PCL 原版](https://github.com/Meloong-Git/PCL)

</div>

> ⚠️ 这是**第三方个人分支**，不是 PCL 官方或 PCL 社区版官方发布的产物。
> 遇到问题请提到[本仓库 Issues](https://github.com/CGZN/PCLCE-Lite-Release/issues)，**不要**向 PCL 或 PCL CE 上游仓库反馈。

> 本仓库 `CGZN/PCLCE-Lite-Release` 是完整发布仓库：`main` 分支保存 PCLCE Lite 当前发布版本（`1.3.3`）的全部源码，并附 `README.md`、`CHANGELOG.md`、`CONTRIBUTING.md` 与 GitHub Releases / 发布产物；开发计划不随源码发布。

## 这是什么

PCLCE Lite 由 **CGZN** 维护，基于 [PCL Community Edition](https://github.com/PCL-Community/PCL-CE) 二次开发，而 PCL CE 本身源自 [Plain Craft Launcher 2](https://github.com/Meloong-Git/PCL)。

本分支的定位是「在原版基础上做减法与加固，并持续迭代」：

- **做减法**：移除遥测上报、地区策略、Link / EasyTier 联机模块、社区提示卡与各类推广入口；
- **做加固**：补齐上游缺失的启动安全防护（旧版 Log4j2 缓解、Minecraft2Shell 缓解、官方 `logging` 通道、版本文件校验与备份恢复）；
- **调策略**：把加载器兼容性从「阻断」改为「只提示」，选择权交还给用户；
- **积极开发**：在保持上述方向的前提下，持续修复缺陷、同步上游安全与严重缺陷修复，并接纳经过评估的新功能。

## 版本号

采用独立语义化版本 `X.Y.Z`（自 `1.0.0` 起不再沿用上游 `65534.` 前缀；更早记录不再列出），当前版本 `1.3.3`。

当前分支从上游 `dev` 分支的 [`5f4dbc2e`](https://github.com/PCL-Community/PCL-CE/commit/5f4dbc2e5dc870929c26f09491a3dafe184c7680) 分出（#3839，位于 `v2.15.1` 之后 69 个提交），此后上游提交按需移植。

> `metadata.json` 中的 `"upstream": "2.12.1"` 沿用上游字段语义，指原版 PCL2 的版本，并非本分支对应的 PCL CE 版本。

## 与上游的差异

### 隐私与联网

- 移除遥测上报、地区策略模块，以及 Link / EasyTier 联机模块。
- 移除启动页的社区提示卡、个性化页的快照版推广横幅、语言设置页的「走向国际化」横幅与翻译平台入口。
- 公告与社区 DoH 服务（含 `doh.pysio.online`）正常使用，不做域名层面的额外限制。

### 下载与加载器

- 游戏下载不受地区限制。
- 加载器兼容性只提示、不阻断：选择页允许同时勾选 Forge、NeoForge、OptiFine 等，提示合并展示，不再置灰、清空已选项或在安装管线中拦截。
- 同时选择多个主加载器时，安装阶段只执行其中一个（Forge 与 NeoForge 同时选定时按 NeoForge 处理），组合能否正常工作需自行判断。
- 同步 OptiFine 对 NeoForge 的兼容处理（`RequiredNeoForgeVersion`），版本列表按要求排序而不隐藏。

### 启动安全

| 能力 | 说明 |
|---|---|
| 启动前安全预检查 | 启动前检测实例是否使用存在已知漏洞的 Log4j2（< 2.10）与 `lwjgl-freetype`（< 3.4）。只提示、不阻断，可勾选「不再提示」 |
| 旧版 Log4j 缓解 | 为 1.7.2–1.16.5 注入 `-Dlog4j.configurationFile`，指向与 Mojang 官方一致的内置修补配置，按 17w15a 边界选择对应布局版本；可在「实例设置 → 高级」按实例关闭，全局开关为 `LaunchAdvanceDisableLegacyLog4jFix` |
| 版本 JSON `logging` 字段 | 实现官方 `logging.client` 通道：下载配置到 `assets/log_configs` 并校验 SHA1 后注入参数；失败自动回退内置配置，不中断启动 |
| Minecraft2Shell 缓解 | 装配库列表时把 `lwjgl-freetype` 的 3.4.3 / 3.4.1 整组替换为 Mojang 修补分支；3.3.3 只替换各平台原生库（核心 Java 绑定保持 3.3.3），覆盖表未命中时由启动前提示与实例页升级入口兜底 |
| 参数优先级 | 用户 / 整合包自带 > 调试级 log4j 配置 > 版本 JSON 官方配置 > 内置修补配置 |

### 版本文件维护与备份

实例概览页的「管理」卡片提供**校验版本文件**，实例设置左栏提供**版本文件备份**子页：

- 校验版本文件时沿 `inheritsFrom` 找到最底层原版版本，对照 Mojang 官方清单比较 `libraries`、`assetIndex`、`downloads`、`logging` 四个字段的全部子字段与库条目内容（`sha1`、`rules` 等）；差异以列表展示，确认后才写入，加载器段、`inheritsFrom` 与个人改动原样保留。
- 写入或恢复前会在版本目录的 `.pclbak/` 子目录生成带时间戳与来源的备份，默认保留最近 5 份（旧版单份 `.json.pclbak` 也可识别）。
- 「版本文件备份」子页列出备份并展示所选备份相对当前文件的差异摘要；恢复前自动把当前文件另存为 `pre-restore` 备份，因此恢复本身可撤销。
- 实例概览页的 **FreeType 安全升级**：对生效的 `lwjgl-freetype` 低于 3.4 且未被原生库覆盖表替换的实例显示升级卡片；确认后只把最底层原版 JSON 中 `org.lwjgl:lwjgl-freetype` 整组条目替换为官方 JSON 声明的 3.4.x 条目（官方仍只声明 3.3.3 时提示无法升级），写入前生成 `freetype` 备份。

### 界面与品牌

- 标题栏与关于页显示名称为 `PCLCE Lite`。
- 软件图标为平涂品牌蓝 `#1171D1` 底色、白色 `PCLCE Lite` 字标（左侧竖排 `PCLCE`、右侧大字 `Lite`）；`icon.png`、`icon.ico`、`icon.icns`、`icon-mac.png`、`icon.svg` 与关于页内嵌图标同步更新。
- 修复实例预设图标不显示的问题，历史配置中的相对路径会自动规范化为打包资源 URI。
- 关于页「查看源代码」指向 [`CGZN/PCLCE-Lite`](https://github.com/CGZN/PCLCE-Lite)（开发仓库）。
- 保留 Minecraft 正版购买劝导：`Beta` / `Release` 构建在未检测到微软正版档案时提示支持正版，「下次一定」不阻断启动；本地 `Debug` 构建不显示。

## 适合谁

- 希望正常使用游戏下载功能的用户；
- 游玩 1.7.2–1.16.5 等旧版本、又在意启动安全的用户；
- 需要同时选择非主流加载器组合的用户。

不适合：

- 需要使用内置联机功能的用户；
- 使用 Windows ARM64、Linux、macOS 或其他非 Windows x64 平台的用户；
- 使用 Windows 8.1 / 7 及更早系统，或未安装 .NET 10 且不使用便携版的用户。

## 支持平台与获取

| 平台 | 架构 | 状态 |
|---|---|---|
| Windows 10 1809 (17763) 及以上 / Windows 11 | x64 | ✅ 支持并验证（唯一发布目标） |
| Windows ARM64 / Linux / macOS | — | ❌ 不在计划内，不验证、不承诺支持 |

- 下载：[Releases](https://github.com/CGZN/PCLCE-Lite-Release/releases)。每个版本提供**框架依赖版**（需要 [.NET 10 Desktop Runtime](https://get.dot.net/10)）与**自带运行时便携版**两个包。
- 更新日志：[CHANGELOG.md](CHANGELOG.md)。
- 问题反馈：[本仓库 Issues](https://github.com/CGZN/PCLCE-Lite-Release/issues)，请不要提交到上游仓库。
- 贡献与开发：[CONTRIBUTING.md](CONTRIBUTING.md)（开发文档链接指向 `docs.pclc.cc`）。

## 许可证与合规

- `PCL.Launcher/`、`PCL.Launcher.Core/` 沿用 [PCL 自定义许可证](https://github.com/CGZN/PCLCE-Lite-Release/blob/main/PCL.Launcher.Core/LICENCE)。
- 其余目录使用 [Apache License 2.0](https://github.com/CGZN/PCLCE-Lite-Release/blob/main/LICENSE)。

按 PCL 许可证的要求，本分支：

1. 明确标注为第三方基于 PCL 的独立二次创作，名称以 `PCL` 开头并带有可辨识的第三方后缀（`PCLCE Lite`）；
2. 在关于页保留原作者**龙腾猫跃**的署名与赞助链接；
3. 公开源代码，并继续以原许可证作为使用指南；
4. 保留 Minecraft 正版购买劝导逻辑；
5. 界面主色相维持蓝色，不提供与赞助解锁类似的功能；
6. 问题反馈指向本分支源码仓库，不引导用户向上游 PCL / PCL CE 反馈。

## 致谢

- [龙腾猫跃](https://github.com/Meloong-Git) —— Plain Craft Launcher 原作者
- [PCL Community](https://github.com/PCL-Community) —— PCL Community Edition 维护团队
- `metadata.json` 中列出的所有第三方组件作者
