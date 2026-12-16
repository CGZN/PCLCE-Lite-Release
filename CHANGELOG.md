# 更新日志

本文件只记录 PCLCE Lite 分支自己的改动。上游 [PCL Community Edition](https://github.com/PCL-Community/PCL-CE) 的历史变更不在此列出，请查阅上游仓库。

版本号规则见 [README](README.md#版本号)。

## 1.3.3 — 2026-12-16

### 文档

- **新增发布仓库 `README.md`**：重写为面向用户的 `PCLCE Lite` 说明，覆盖版本号规则与上游基线、启动安全（旧版 Log4j 缓解、官方 `logging` 通道、Minecraft2Shell 运行期原生库替换、FreeType 安全升级）、版本文件校验与 `.pclbak/` 多份备份/恢复、加载器组合只提示策略、品牌图标、支持平台与许可证合规要求。
- 同步本文件：补齐 `1.0.0` 至 `1.3.3` 的变更记录，并将文档中的分支名称统一为 `PCLCE Lite`。
- `CONTRIBUTING.md` 补充说明发布仓库同样保存 `README.md`。

## 1.3.2 — 2026-12-16

### 修复

- **调试级 Log4j 配置开关统一配置键**：`ArgumentsJvm._AddDebugLog4jConfigJvmArgs` 与 `Log4jSecurity.CanMitigate` 改为按 `instance.PathInstance` 读取 `UseDebugLof4j2Config`，与实例设置页读写的键一致。修复未启用版本隔离的实例切换「使用调试级别 log4j 配置文件」不生效，以及缓解判定读不到该开关而漏掉「启用调试配置时不注入」判断的问题。
- 同步修正 `Log4jSecurity` 注释与 `PLAN.md` 不变量 2 的键约定说明。

## 1.3.1 — 2026-12-16

### 文档

- 校对 `PLAN.md` 与代码注释、语言包文案：修正提交统计、语言包键数统计、Log4j 配置布局映射（1.7–1.11.2 使用 `XMLLayout`）、路径包含判断的大小写语义、FreeType 安全阈值常量职责、FreeType 一键升级条目来源与返回条件、依赖审计输出说明与上游 tag 说明。
- 四个完整语言包中过时的备份位置文案统一改为版本目录的 `.pclbak` 文件夹。
- 修正 `Log4jSecurity` 注释中的发布时间回退阈值（Log4j 低于 2.10），以及 `VersionJsonSync` 中 `GetOutdatedFreeTypeVersion` 与 `BuildFreeTypeUpgrade` 的判定条件说明。

## 1.3.0 — 2026-12-16

### 新增

- **依赖漏洞巡检**：新增 `scripts/audit-packages.sh`，对解决方案（含传递依赖）执行 `dotnet list package --vulnerable --include-transitive --format json`；发现已知漏洞时输出报告并以退出码 1 结束。
- `build-test.yml` 增加 Ubuntu `audit` 任务；`release-publish.yml` 增加 `audit` 任务，`changelog` 任务依赖审计通过后才创建草稿 Release。

### 说明

- 当前全量依赖审计无已知漏洞；`PLAN.md` 的 SOP 与验收门禁加入依赖审计步骤。

## 1.2.0 — 2026-12-16

### 测试

- 新增 `MetadataConsistencyTest` 门禁：校验 `metadata.json` 可解析、`PCL.Launcher.csproj` 四处版本字段与 `version.base` 一致、四个完整语言包不缺基准语言（`zh-CN`）的键。
- 新增 `SecurityDetectionTest`、`Log4jSecurityTest`、`LoggingConfigTest`；`FreeTypeNativeOverrideTest` 补充 3.4.3 / 3.4.1 成对映射校验及覆盖表加载后库列表替换测试；`Log4jSecurity` 抽出 internal 纯判定重载供测试使用。

### 修复

- 版本文件备份恢复与轮转边界：恢复最旧备份时不被本次轮转删除、同秒备份按 `Sequence` 排序、文件名固定使用公历、`ReadJson` 校验字段类型、复制或写入失败清理残留文件、恢复后按 `PathInstance` 重载实例；`Log4jSecurity.CanMitigate` 恢复短路判定。

## 1.1.1 — 2026-12-16

### 安全

- **Minecraft2Shell 3.3.3 原生库覆盖**：覆盖表新增 `lwjgl-freetype` 3.3.3 各平台原生库 classifier 的映射（`3.4.3-mojang-2.15.0`，x86 为 `3.4.1-mojang-2.15.0.3`，`natives-macos-patch` 映射到 `natives-macos`），核心 Java 绑定保持 3.3.3，避免与 3.4.x 核心 API 不兼容。
- 修补检测改为扫描生效库列表中所有带 `-mojang-` 的条目（`SecurityDetection.GetPatchedLibraryVersion`），3.4.x 整体替换与 3.3.3 原生库替换均可识别；启动前日志显示声明版本与修补版本。

### 测试

- 新增 `FreeTypeNativeOverrideTest`。

### 说明

- 经核查 Mojang 未为 1.20.5–1.21.11 提供 3.3.3 修补分支，仅在 3.4.x 上发布 `-mojang-` 修补版；覆盖表未命中的本地库或加载器声明实例仍由启动前提示兜底。

## 1.1.0 — 2026-12-16

### 新增

- **版本文件差异对比增强**：覆盖 `libraries`、`assetIndex`、`downloads`、`logging` 四个同步字段的全部子字段与库条目内容（含 `sha1` / `rules` 等）。
- **多份版本文件备份**：新增 `VersionFileBackupStore`，备份存于版本目录 `.pclbak/` 子目录，按 `yyyyMMdd-HHmmss-<sync|freetype|pre-restore>[-n].json` 命名，保留最近 5 份，并识别旧版单份 `<原版>.json.pclbak`。
- 新增实例设置子页「版本文件备份」：列出全部备份、展示所选备份相对当前版本文件的差异摘要，确认后恢复并在恢复前自动生成 `pre-restore` 备份。

### 测试

- 新增 `VersionJsonSyncTest`、`VersionFileBackupStoreTest`；`PageCatalogTest` 子页数更新为 40。

## 1.0.1 — 2026-12-16

### 变更

- 标题栏与关于页显示名改为 `PCLCE Lite`；关于页内嵌图标换为 512px 新字标图标，`brand-wordmark.svg` 同步更新。

## 1.0.0 — 2026-12-16

### 新增

- **版本号改用独立语义化版本 `X.Y.Z`**：自 `1.0.0` 起不再沿用 `65534.` 前缀，历史 `65534.*` 记录保留在本文件下方。
- **FreeType 安全升级**：实例概览页检测到生效的 `lwjgl-freetype` 低于 3.4 且非 `-mojang-` 时显示「FreeType 安全升级」卡片；确认后只把最底层原版 JSON 中 `org.lwjgl:lwjgl-freetype` 整组条目替换为官方清单声明的 3.4.x 条目（官方仍为 3.3.3 时提示无法升级），其余库与字段、加载器段原样保留，写入前生成本地 `.pclbak` 备份。

### 测试

- 新增 `FreeTypeUpgradeTest`。

## 65534.11.3.3 — 2026-12-16

### 调整

- **更换软件图标为 `PCLCE Lite` 字标**：平涂品牌蓝 `#1171D1` 方形底、白色字标 —— 左侧竖排小字 `PCLCE`，右侧大字 `Lite`。`icon.png`、`icon.ico`、`icon.icns`、`icon-mac.png`、`icon.svg` 同步更新；界面标题栏与关于页的显示名仍为 `PCLCE-65534`。

## 65534.11.3.2 — 2026-12-16

### 变更

- **项目转入维护状态**：不再主动添加新功能，仅进行安全修复、严重缺陷修复和必要的上游修复同步；三语 README 已注明维护状态。

### 文档

- 校正三语 README 的上游基线：由误标的 PCL CE 2.12.1 改为实际分叉点 `5f4dbc2e`（2026-11-22，#3839，位于 `v2.15.1` 之后 69 个提交），并说明 `metadata.json` 的 `"upstream": "2.12.1"` 指原版 PCL2 版本。
- 更新版本徽章与版本号规则示例到 65534.11.3.2，修正构建配置说明；补充框架依赖版与便携版两种产物说明，以及加载器组合策略、软件图标、实例预设图标等 10.x / 11.x 差异。
- 修正 `Metadata.cs` 中 `UpstreamVersion` 的注释与 `CONTRIBUTING.md` 中过时的仓库链接。

## 65534.11.3.1 — 2026-12-15

### 调整

- **图标改为蓝底白字、单行排布**：11.3.0 的白底蓝字两行排布改为品牌蓝渐变底、白色等线粗体，`PCLCE-65534` 单行居中（96px 及以上）；64px 及以下简化为单行 `PCL` 以保持可读。`icon.png`、`icon.ico`、`icon.icns`、`icon-mac.png`、`icon.svg` 同步更新。

## 65534.11.3.0 — 2026-12-15

### 新增

- **更换软件图标**：不再使用上游 PCL CE 的图标，改用本分支自己的设计 —— 沿用 README 字标的等线体与品牌蓝 `#2F6FD0`，白底圆角方形上排两行 `PCLCE` / `65534`。同步替换 `icon.png`、`icon.ico`、`icon.icns`、`icon-mac.png` 与 `icon.svg`；`icon.ico` / `icon.icns` 按尺寸做了适配：64px 及以上为常规等线，32–48px 改用等线粗体，24px 及以下简化为单行 `PCL`，避免小尺寸下细笔画糊成一团。

## 65534.11.2.1 — 2026-12-15

### 修复

- **修复 65534.11.2.0 启动即崩溃**：该版本在 `metadata.json` 许可清单的 `Microsoft.Bcl.Cryptography` 条目里误写入了未转义的换行符，JSON 非法；启动时 `PCL.Core.App.Basics` 静态初始化反序列化元数据抛出 `JsonException`（`'0x0A' is invalid within a JSON string. Path: $.licenses[18].info`），进程直接退出。现已改为正确的 `\n` 转义，并校验 `metadata.json` 为合法 JSON。

## 65534.11.2.0 — 2026-12-15

### 安全

- **升级 `Microsoft.Bcl.Cryptography` 10.0.2 → 10.0.16**：消除 NuGet 审计（NU1903）报出的高危漏洞 GHSA-jhxf-6qff-p2jg / CVE-2026-128145（.NET 校验深度嵌套 JSON/CBOR 输入时 CPU 耗尽型拒绝服务，CVSS 7.5）。该包由 `System.IdentityModel.Tokens.Jwt 8.23.0` → `Microsoft.IdentityModel.Tokens` 传递引入，上游 8.23.0 与 8.25.0 仍固定 10.0.2，因此在 `PCL.Core` 显式引用补丁版覆盖；10.0.16 与项目运行的 .NET 10 对齐，`net10.0` 下无额外依赖，产物中该 DLL 已更新。
- 便携版自带 `Microsoft.NETCore.App 10.0.16`，运行时侧不受影响；框架依赖版的运行时风险取决于用户安装的 .NET 10 桌面运行时版本。

## 65534.11.1.0 — 2026-12-15

### 修复

- **Forge 卡片重新给出 OptiFine 的 NeoForge 版本要求**：OptiFine 声明了 `RequiredNeoForgeVersion` 时，Forge 一侧不再显示「仅兼容特定版本的 Forge」，改为用它要求的版本号提示「仅兼容 NeoForge 119」（复用 `Download.Version.Optifine.CompatibleNeoForge`），不再留下空白。

## 65534.11.0.0 — 2026-12-15

### 修复

- **实例预设图标不显示**：实例设置 → 概览 → 个性化 → 图标 中选定的预设图标（圆石、草方块、命令方块等）此前只把相对路径 `Blocks/xxx.png` 写进配置，界面把这个值当成文件路径去加载，结果图标空白（只有「自动」按实例类型给的内置图标正常）。现在预设图标统一补全为打包资源 URI（`avares://…/Assets/Images/Blocks/xxx.png`），并在读取侧做一次规范化，历史配置里的相对路径也会自动修正。
- 图标下拉框的「当前选中」判断同时接受相对路径与资源 URI 两种形态，旧数据不会出现「已设置图标但下拉框显示自动」。
- 概览页顶部版本条目、实例列表与启动页实例列表统一改用规范化后的图标取值。

## 65534.10.1.0 — 2026-12-15

### 修复

- **兼容性提示会互相顶掉**：卡片提示改为逐条收集后合并展示（多条用「；」连接），不再只显示最先命中的那一条。此前同时选中 Forge 与 NeoForge 再叠加 OptiFine 时，「与 NeoForge 不兼容」会被 OptiFine 的版本口径提示顶掉，Forge 卡片显示「仅兼容特定版本的 Forge」，NeoForge 卡片则什么也不显示。
- **要求 NeoForge 的 OptiFine 不再对 Forge 报版本口径**：`RequiredNeoForgeVersion` 非空说明该 OptiFine 构建面向 NeoForge，Forge 一侧不再显示「仅兼容特定版本的 Forge」。
- OptiFine 既未声明 Forge 版本要求、也未声明 NeoForge 版本要求时，Forge 一侧改显示「不兼容 Forge 和 NeoForge」，不再笼统写成「仅兼容特定版本的 Forge」。

## 65534.10.0.0 — 2026-12-15

### 变更（本分支策略）

- **不再阻止加载器组合**：选择界面不再因兼容性问题拒绝选择或置灰卡片，两个主加载器、OptiFine 与任意加载器都可以同时选中；安装管线的组合校验只保留「缺少必需依赖」与「该版本不存在」两类，其余交给用户自己判断。
- **不再清空已选项**：选中某个加载器时不再自动清空其它已选加载器及其附属组件。
- **兼容性只作提示**：卡片上以「已选版本 | 提示」的形式展示，例如「仅兼容特定版本的 Forge」「与 NeoForge 不兼容」。

### 修复（同步上游）

- **OptiFine 对 NeoForge 的兼容**：解析 OptiFine 列表里的 `NeoForge #N` 标记为独立的 `RequiredNeoForgeVersion`，不再把 `NeoN` 塞进 `RequiredForgeVersion`。这同时消除了一处格式化异常——26.3 的 OptiFine K3 声明的是 `NeoForge #118/#119`，旧代码会把 `"Neo118"` 交给 `Convert.ToDouble`；该转换改为 `int.TryParse`。
- OptiFine 版本列表按已选 Forge / NeoForge 的版本要求排序（符合要求的排在前面，但不隐藏其余版本）；NeoForge 版本列表同理。
- OptiFine 版本详情新增「仅兼容 NeoForge {0}」；原文案「兼容 Forge {0}」改为「仅兼容 Forge {0}」。
- `RequiredNeoForgeVersion` 非空时，不再提示「与 OptiFine 不兼容」；仅在声明的版本与所选 NeoForge 对不上时提示「仅兼容特定版本的 NeoForge」。

### 说明

- 以 cherry-pick 方式同步自上游 `10ff8d74`（#4031），保留原作者信息；冲突处按上述「只提示不阻断」策略改写。
- 新增语言键只补入中英四个完整语言包，`es-ES` / `fr-FR` / `ja-JP` 仍走回退。

## 65534.9.1.0 — 2026-12-15

### 修复（同步上游）

- **微软账号登录弹窗的按钮不再消失**：`MyMsgLogin` 的三个按钮（重新打开网页、复制代码、取消）原先只设置了文本与配色，未恢复可见性；而对话框基类在初始化时会隐藏所有无文本按钮，导致实际渲染后按钮不可见、无法操作。现在在设置配色时一并置为可见。

### 说明

- 以 cherry-pick 方式同步自上游 `e8c7120c`（#3909），保留原作者信息。

## 65534.9.0.0 — 2026-12-15

### 安全（同步上游）

- **缓解 Minecraft2Shell**：新增原生库覆盖表（`Resources/lwjgl-native-overrides.json`）与 `NativeOverrides`，装配库列表时把 `lwjgl-freetype` 的 `3.4.3` / `3.4.1` 及其各平台变体替换为 Mojang 修补分支（`3.4.3-mojang-2.15.0`、`3.4.1-mojang-2.15.0.3`），并移除同坐标的旧变体。
- 覆盖表只处理 3.4.3 与 3.4.1，**不含 3.3.3**；1.20.5–1.21.11 实例仍依赖启动前提示，未解决根本问题。
- 启动前安全检查会识别带 `-mojang-` 后缀的修补版本，日志改为「已应用 Mojang 修补版本」，不再笼统判定为安全。

### 修复（同步上游）

- 路径包含检查按平台区分大小写：解压落盘与库路径越界判断统一走 `Files.IsPathWithinDirectory`，避免 Windows 上大小写不同导致的误判。

### 说明

- 以上两项以 cherry-pick 方式同步自上游 `cc00e37a`（#3995）与 `12d226f8`（#3901），保留原作者信息。

## 65534.8.1.0 — 2026-12-15

### 文档

- README 头部图标替换为蓝色等线体 `PCLCE-65534` 字标（`brand-wordmark.svg`），三语同步。

## 65534.8 — 2026-12-15

### 变更

- 标题栏左侧品牌标识改为白色等线体（DengXian）文字 `PCLCE-65534`，替换原有的 PCL 图形标识并移除 CE 徽章。字体缺失时依次回退到微软雅黑与内嵌字体。

### 恢复

- 恢复对社区 DoH 服务器 `doh.pysio.online` 的访问，DoH 重新使用 `doh.pub`、`doh.pysio.online`、`cloudflare-dns.com` 三源竞速，不再按公告设置裁剪。
- 公告数据源（含 `staticassets.naids.com`）恢复为不受额外限制的正常访问。

## 65534.7 — 2026-12-14

### 移除

- 设置 → 个性化「基础」卡片中的快照版推广横幅（「蓝色困境」提示与「获取官方快照版」按钮）。该按钮实际跳转的是爱发电打赏页，一并移除。

### 文档

- 重写三语 README，改为本分支说明（此前沿用上游 PCL CE 的内容与徽章）。
- 补充本文件。

## 65534.6 — 2026-12-14

### 移除

- 启动页的「PCL CE 提示」卡片，及其隐藏输入逻辑与配置项 `UiLauncherCEHint`。
- 语言设置页的「走向国际化」横幅，以及「前往翻译平台」「提交 Pull Request」两个入口。
- 启动器公告、DoH 对社区服务器的依赖：公告设为「关闭所有公告」后不再访问公告数据源；DNS over HTTPS 不再使用 `doh.pysio.online`，仅保留 `doh.pub` 与 `cloudflare-dns.com`。

### 变更

- 关于页第三行显示名称改为 `PCLCE-65534`，「查看源代码」指向本仓库。

### 说明

- DoH 服务器列表在进程启动时确定，修改公告设置后需重启启动器生效。

## 65534.5 — 2026-12-14

### 新增

- 实例概览页「管理」卡片新增**校验版本文件**：沿 `inheritsFrom` 定位原版版本，对照 Mojang 官方清单比较 `libraries`、`assetIndex`、`downloads`、`logging` 四个字段；差异以列表展示，用户确认后才写入，写前在同目录保留 `.pclbak` 备份。
- 安装流程收尾新增版本安全性检查：`lwjgl-freetype` 低于 3.4 且版本为 1.20.5 及以上时写警告日志。

### 修复

- 版本同步成功后刷新实例展示项；「已是最新」提示不再使用成功样式。
- FreeType 阈值常量统一到 `SecurityDetection`，避免启动提示与安装审计各自漂移。

## 65534.4 — 2026-12-14

### 新增

- 支持版本 JSON 的 `logging` 字段：解析 `logging.client`，把官方日志配置下载到 `assets/log_configs`，校验 SHA1 后注入 `-Dlog4j.configurationFile`。下载失败不中断启动，自动回退到内置修补配置。

### 修复

- 日志配置加载器改为阻塞后续任务，避免官方配置尚未落盘就装配 JVM 参数。
- 加载器无条件写入输出，防止空输入传递到下游导致整条启动链路失败。
- `CanMitigate` 与调试级 log4j 开关统一按 `PathIndie` 判定，避免两者不一致时漏注入。

## 65534.3 — 2026-12-14

### 新增

- 为 1.7.2–1.16.5 注入 Log4j 修补配置。内置 Mojang 官方 `client-1.12.xml` / `client-1.7.xml`（SHA1 与官方版本 JSON 一致），按 17w15a 边界选择，避免 `XMLLayout` / `LegacyXMLLayout` 不匹配导致崩溃。
- 实例设置 → 高级新增「禁用旧版本 Log4j 修复配置」；全局开关为 `LaunchAdvanceDisableLegacyLog4jFix`。

### 说明

- `-Dlog4j2.formatMsgNoLookups` 仅对 Log4j ≥ 2.10 生效，对 1.7.2–1.16.5 是空操作，因此需要配置文件方案。
- 用户或整合包已自带 `configurationFile`、启用调试级 log4j、实例目录存在 `log4j2.xml` 时，一律不注入。

## 65534.2 — 2026-12-14

### 新增

- 启动前安全预检查：检测实例是否使用存在已知漏洞的 Log4j2（< 2.10）与 `lwjgl-freetype`（< 3.4）。只提示、不阻断，支持「不再提示」。
- 恢复 Minecraft 正版购买劝导，固定按中国大陆环境处理，不阻断启动。

### 说明

- 本版本只做告知，不消除风险；实际修复在 65534.3、65534.4 与 65534.5 中。

## 65534.1 — 2026-11-24

### 变更

- 分支基线：移除遥测、地区策略与 Link / EasyTier 模块，收敛核心层结构。

### 不知道

- 该版本之前的改动没有逐条记录，无法列出。
- 早期具体是哪些界面或行为被调整，已无从考证。

---

发布时间以 git 提交时间为准。本文件从 65534.7 起才开始维护，早期版本条目是根据提交记录回填的。
