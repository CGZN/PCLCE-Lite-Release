[简体中文](README.md) | [English](README-EN.md) | **繁體中文**

# PCLCE Lite

<div align="center">

**PCL Community Edition 的個人分支**

![Version](https://img.shields.io/badge/version-2.3.2-1171D1?style=for-the-badge)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D4?style=for-the-badge&logo=windows)

[下載](https://github.com/CGZN/PCLCE-Lite-Release/releases) |
[更新日誌](CHANGELOG.md) |
[提交問題](https://github.com/CGZN/PCLCE-Lite-Release/issues) |
[原始碼](https://github.com/CGZN/PCLCE-Lite-Release) |
[上游 PCL CE](https://github.com/PCL-Community/PCL-CE) |
[PCL 原版](https://github.com/Meloong-Git/PCL)

</div>

> ⚠️ 這是**第三方個人分支**，不是 PCL 官方或 PCL 社群版官方發佈的產物。
> 遇到問題請提到[本儲存庫 Issues](https://github.com/CGZN/PCLCE-Lite-Release/issues)，**不要**向 PCL 或 PCL CE 上游儲存庫回饋。

## 這是什麼

PCLCE Lite 由 **CGZN** 維護，基於 [PCL Community Edition](https://github.com/PCL-Community/PCL-CE) 二次開發，而 PCL CE 本身源自 [Plain Craft Launcher 2](https://github.com/Meloong-Git/PCL)。

本分支的定位是「在原版基礎上做減法與加固，並持續迭代」：

- **允許下載**：移除中國大陸地區不允許下載遊戲的限制；
- **做減法**：移除遙測回報、地區策略、Link / EasyTier 連線模組、社群提示卡與各類推廣入口；
- **做加固**：補齊上游缺少的啟動安全防護（舊版 Log4j2 緩解、Minecraft2Shell 緩解、官方 `logging` 通道、版本檔案校驗與備份復原）；
- **調策略**：把載入器相容性從「阻擋」改為「只提示」，選擇權交還給使用者；
- **積極開發**：在保持上述方向的前提下，持續修復缺陷、同步上游安全與嚴重缺陷修復，並接納經過評估的新功能。

## 與上游的差異

### 隱私與連線

- 移除遙測回報、地區策略模組，以及 Link / EasyTier 連線模組。
- 移除啟動頁的社群提示卡、個人化頁的快照版推廣橫幅、語言設定頁的「走向國際化」橫幅與翻譯平台入口。
- 公告與社群 DoH 服務（含 `doh.pysio.online`）正常使用，不做網域層面的額外限制。

### 下載與載入器

- 遊戲下載不受地區限制。
- 載入器相容性只提示、不阻擋：選擇頁允許同時勾選 Forge、NeoForge、OptiFine 等，提示合併展示，不再變灰、清空已選項目或在安裝管線中攔截。
- 同時選擇多個主載入器時，安裝階段只執行其中一個（Forge 與 NeoForge 同時選定時按 NeoForge 處理），組合能否正常運作需自行判斷。
- 同步 OptiFine 對 NeoForge 的相容處理（`RequiredNeoForgeVersion`），版本清單按要求排序而不隱藏。

### 啟動安全

| 能力 | 說明 |
|---|---|
| 啟動前安全預檢查 | 啟動前偵測實例是否使用存在已知漏洞的 Log4j2（< 2.10）與 `lwjgl-freetype`（< 3.4）。只提示、不阻擋，可勾選「不再提示」 |
| 舊版 Log4j 緩解 | 為 1.7.2–1.16.5 注入 `-Dlog4j.configurationFile`，指向與 Mojang 官方一致的內建修補設定，依 17w15a 邊界選擇對應版面版本；可在「實例設定 → 進階」按實例關閉，全域開關為 `LaunchAdvanceDisableLegacyLog4jFix` |
| 版本 JSON `logging` 欄位 | 實作官方 `logging.client` 通道：將設定下載到 `assets/log_configs` 並校驗 SHA1 後注入參數；失敗自動回退內建設定，不中斷啟動 |
| Minecraft2Shell 緩解 | 組裝程式庫清單時依 `lwjgl-freetype` 自身版本動態判定：任意 3.3.x / 3.4.x 與舊版 `-mojang` 建置的原生程式庫替換為 Mojang 2.15.0 修補分支；3.4.3 / 3.4.1 核心程式庫同步整組替換，3.3.x 只替換各平台原生程式庫（核心 Java 綁定維持原版本）；未命中時由啟動前提示與實例頁升級入口把關 |
| 參數優先順序 | 使用者／整合包自帶 > 除錯級 log4j 設定 > 版本 JSON 官方設定 > 內建修補設定 |

### 版本檔案維護與備份

實例概覽頁的「管理」卡片提供**校驗版本檔案**，實例設定左欄提供**版本檔案備份**子頁：

- 校驗版本檔案時沿 `inheritsFrom` 找到最底層原版版本，對照 Mojang 官方清單比較 `libraries`、`assetIndex`、`downloads`、`logging` 四個欄位的全部子欄位與程式庫項目內容（`sha1`、`rules` 等）；差異以清單呈現，確認後才寫入，載入器區段、`inheritsFrom` 與個人改動原樣保留。
- 寫入或復原前會在版本目錄的 `.pclbak/` 子目錄產生帶時間戳與來源的備份，預設保留最近 5 份（舊版單份 `.json.pclbak` 也可識別）。
- 「版本檔案備份」子頁列出備份並展示所選備份相對目前檔案的差異摘要；復原前自動把目前檔案另存為 `pre-restore` 備份，因此復原本身可撤銷。
- 實例概覽頁的 **FreeType 安全升級**：對生效的 `lwjgl-freetype` 低於 3.4 且未被原生程式庫覆蓋表替換的實例顯示升級卡片；確認後只把最底層原版 JSON 中 `org.lwjgl:lwjgl-freetype` 整組項目替換為官方 JSON 宣告的 3.4.x 項目（官方仍只宣告 3.3.3 時提示無法升級），寫入前產生 `freetype` 備份。

### 介面與品牌

- 標題列與關於頁顯示名稱為 `PCLCE Lite`。
- 軟體圖示為平塗品牌藍 `#1171D1` 底色、白色 `PCLCE Lite` 字標（左側直排 `PCLCE`、右側大字 `Lite`）；`icon.png`、`icon.ico`、`icon.icns`、`icon.svg` 與關於頁內嵌圖示同步更新。
- 修復實例預設圖示不顯示的問題，歷史設定中的相對路徑會自動規範化為封裝資源 URI。
- 關於頁的「關於」卡片列出 Plain Craft Launcher 2、PCL Community Edition、PCLCE-65534 與 PCLCE Lite 的相互關係與官網入口，PCLCE Lite 一列顯示目前版本；「開發者」卡片列出龍騰貓躍、PCL Community 與 CGZN；「特別鳴謝」列出提供協助的個人與組織。
- 保留 Minecraft 正版購買勸導：`Beta` / `Release` 建置在未偵測到 Microsoft 正版設定檔時提示支持正版，「下次再說」不阻擋啟動；本機 `Debug` 建置不顯示。

## 適合誰

- 希望正常使用遊戲下載功能的使用者；
- 遊玩 1.7.2–1.16.5 等舊版本、又在意啟動安全的使用者；
- 需要同時選擇非主流載入器組合的使用者。

不適合：

- 需要使用內建連線功能的使用者；
- 使用 Windows ARM64、Linux、macOS 或其他非 Windows x64 平台的使用者；
- 使用較老的 Windows 10 及更早系統，或未安裝 .NET 10 且不使用可攜版的使用者。

## 支援平台與取得

| 平台 | 架構 | 狀態 |
|---|---|---|
| Windows 10 1809 (17763) 及以上 / Windows 11 | x64 | ✅ 支援並驗證（唯一發佈目標） |
| Windows ARM64 / Linux / macOS | — | ❌ 不在計畫內，不驗證、不承諾支援 |

- 下載：[Releases](https://github.com/CGZN/PCLCE-Lite-Release/releases)。每個版本提供**框架相依版**（需要 [.NET 10 Desktop Runtime](https://get.dot.net/10)）與**自帶執行階段可攜版**兩個套件。
- 更新日誌：[CHANGELOG.md](CHANGELOG.md)。
- 問題回饋：[本儲存庫 Issues](https://github.com/CGZN/PCLCE-Lite-Release/issues)，請不要提交到上游儲存庫。
- 貢獻與開發：[CONTRIBUTING.md](CONTRIBUTING.md)（開發文件連結指向 `docs.pclc.cc`）。

## 授權條款與合規

- `PCL.Launcher/`、`PCL.Launcher.Core/` 沿用 [PCL 自訂授權條款](https://github.com/CGZN/PCLCE-Lite-Release/blob/main/PCL.Launcher.Core/LICENCE)。
- 其餘目錄使用 [Apache License 2.0](https://github.com/CGZN/PCLCE-Lite-Release/blob/main/LICENSE)。

依 PCL 授權條款的要求，本分支：

1. 明確標註為第三方基於 PCL 的獨立二次創作，名稱以 `PCL` 開頭並帶有可辨識的第三方後綴（`PCLCE Lite`）；
2. 在關於頁保留原作者**龍騰貓躍**的署名與贊助連結；
3. 公開原始碼，並繼續以原授權條款作為使用指南；
4. 保留 Minecraft 正版購買勸導邏輯；
5. 介面主色相維持藍色，不提供與贊助解鎖類似的功能；
6. 問題回饋指向本分支原始碼儲存庫，不引導使用者向上游 PCL / PCL CE 回饋。

## 致謝

- [龍騰貓躍](https://github.com/Meloong-Git) —— Plain Craft Launcher 原作者
- [PCL Community](https://github.com/PCL-Community) —— PCL Community Edition 維護團隊
- [MerlinKitsune](https://github.com/MerlinKitsune) —— 提供了部分高品質程式碼
- `metadata.json` 中列出的所有第三方元件作者
