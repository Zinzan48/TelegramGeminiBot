# TelegramGeminiBot（繁體中文）

> [!IMPORTANT]
> v0.2.0 改了設定格式，`AllowedChatIds` 留空現在代表誰都不回。Gemini CLI 也從 2026-06-18 起不再接受
> 個人 Google 帳號登入。升級前先看 [CHANGELOG 的升級指南](CHANGELOG.md#upgrading-from-010)。

用 .NET 10 寫的小服務，把 Telegram bot 接到 AI 命令列工具上，可以選
[Gemini CLI](https://github.com/google-gemini/gemini-cli) 或
[Antigravity CLI（`agy`）](https://antigravity.google/docs/getting-started)。收到訊息就丟給 CLI 跑 headless 模式，
答案再傳回 Telegram。每個聊天室最近的對話存在 SQLite，bot 才接得上前文。

[English](README.md)

## 選擇後端

| | Gemini CLI | Antigravity CLI（帳號登入） | Antigravity CLI（API key） |
|---|---|---|---|
| `GeminiProfiles[].Backend` | `GeminiCli` | `Antigravity` | `Antigravity` |
| 驗證方式 | 付費 Gemini API key，或 Code Assist Standard／Enterprise | 你的 Google 帳號（存在系統 keyring） | Gemini API key，並設 `AntigravityAuth: GeminiApiKey` |
| 誰能用這個 bot | 你允許的人 | 只有你自己（限一個私聊） | 你允許的人 |
| 額度 | 你的 API 帳單 | 你個人的 Antigravity 額度（每 5 小時／每週） | 你的 API 帳單 |
| 安裝 | `npm install -g @google/gemini-cli`（需要 Node.js，見[需求](#需求)） | Windows：`irm https://antigravity.google/cli/install.ps1 \| iex`<br>macOS／Linux：`curl -fsSL https://antigravity.google/cli/install.sh \| bash` | 同左 |

### 條款

架這個 bot，就代表你同意它用到的每個服務的條款。以下是 2026-12-20 讀過的版本整理，不是法律意見，
條款也可能改，部署前請自己再看一次。條文引用維持英文原文，完整說明見[英文 README 的 Terms](README.md#terms)。

**bot 怎麼呼叫 CLI**：bot 直接啟動官方的 `gemini` 或 `agy`，完全不碰它們的登入憑證，兩家都允許這種用法。

- [Antigravity 條款](https://antigravity.google/terms/)第 6 條允許 "using the Antigravity CLI in headless mode"、
  "wrapping it with a third-party user interface"。同一條禁止：在官方 runtime 以外使用 OAuth token、把 agy 當成
  "a raw model proxy for an external agent loop"，以及 "sharing, pooling, or reselling individual entitlements across multiple users"。
- [Gemini CLI 的條款頁](https://github.com/google-gemini/gemini-cli/blob/main/docs/resources/tos-privacy.md)寫明，
  用第三方軟體拿 CLI 的 OAuth 登入去連背後的服務違反 Google 條款。適用哪份條款看登入方式，用 API key 就適用 Gemini API 條款。

**誰可以用你的 bot**

| 情境 | 條款怎麼說 |
|---|---|
| agy 帳號登入，只有你用 | 可以。 |
| agy 帳號登入，給別人用 | 不行（Antigravity 第 6(c) 條）。`AllowedChatIds` 不是剛好一個私聊，bot 就不會啟動。 |
| agy 搭配 Gemini API key 給多人用 | Antigravity 條款沒寫 6(c) 是否涵蓋 API key，下面的 Gemini API 條款照樣適用。 |
| 用 Gemini API key（兩種後端皆同） | [Gemini API 條款](https://ai.google.dev/gemini-api/terms)（2026-03-23 生效）：你要滿 18 歲；應用程式不能 "directed towards or is likely to be accessed by individuals under the age of 18"；用途限 "professional or business purposes, not for consumer use"。 |
| 免費的 Gemini API key | Google 會用提示詞改善產品，也可能有人工審閱；條款要求 "Do not submit sensitive, confidential, or personal information"。群組訊息會帶成員名字，給別人用請改用付費 key。 |
| 使用者在歐洲經濟區、英國、瑞士 | 只能提供付費服務給他們。 |

Gemini API 的[可用地區](https://ai.google.dev/gemini-api/docs/available-regions)包含台灣、歐洲經濟區、英國、瑞士，
不含中國大陸和香港。Gemini CLI 的個人 Google 登入在 2026-06-18 停了
（[官方公告](https://developers.googleblog.com/en/an-important-update-transitioning-gemini-cli-to-antigravity-cli/)）。

**Telegram 的要求**：[Bot 開發者條款](https://telegram.org/tos/bot-developers)第 4 節規定每個 bot 都要有隱私權政策，
並在 @BotFather 設定。預設的 [Standard Bot Privacy Policy](https://telegram.org/privacy-tpa) 不允許未經使用者授權就把資料
分享給第三方（6.2），而這個 bot 會把訊息送給 Google，所以要發布自己的政策，可以從
[PRIVACY.template.md](PRIVACY.template.md) 改起。條款還要求使用者資料 "encrypted at rest and stored separately from its encryption key"（4.4a）、
使用者要求時刪除（4.2），以及取得使用者 "explicit, active and revocable consent"（4.3）。bot 用
`ChatHistory:EncryptionKey` 和 `/reset` 處理前兩項，`/help` 和 `/privacy` 會告訴使用者訊息送去哪裡；這樣算不算 4.3 的同意，
要你自己判斷。

**Google APIs 條款**：[Google APIs Terms of Service](https://developers.google.com/terms) 也要求提供隱私權政策，寫明與 Google
分享了什麼（3d），並禁止把憑證寫進開源程式碼（4b）、暗示 Google 背書（6c）。

專案名稱用了 "Gemini"，但我們找不到 Google 目前的品牌使用規範：試過的商標規範頁面都已搬走或不存在。

## 免責聲明

TelegramGeminiBot 是獨立的非官方專案，與 Google、Telegram 沒有任何關聯，也沒有獲得贊助或背書。Gemini 和 Antigravity
是 Google LLC 的商標，Telegram 是 Telegram Group Inc. 的商標，名稱只用來說明這個軟體連接的服務。

架設 bot 的人要自己負責遵守上面的條款、決定讓誰使用，並為 AI 透過 bot 說的話負責。Antigravity 條款第 4 條也把 AI agent
的行為責任放在使用者身上。AI 的回答可能有錯或冒犯人，不能拿來當醫療、法律、財務或其他專業建議。

本軟體依 [MIT 授權](LICENSE)「按原樣」提供，不附任何保證。

### 測過什麼

2026-11-15 用 agy 1.5.9 測過：叫它讀一個放了假 token 的檔案，它回 `Permission denied for read_file: Matches user-configured deny rule`；
用預設的 `CliHome` 時登入照常可用，對話也沒有跑進個人的 agy 紀錄。agy 會自己更新，更新後重跑一次 `doctor`。
Gemini CLI 後端這一版沒有做端到端測試。

## 下載 Release 版本

每個 [release](https://github.com/Zinzan48/TelegramGeminiBot/releases) 都有六個 zip，由 GitHub Actions 從打 tag 的那個 commit 編譯：

| 平台 | 內含 .NET（zip 約 32 MB） | 需要 .NET 10 Runtime（zip 約 2.5 MB） |
|---|---|---|
| Windows x64 | `…-win-x64-self-contained.zip` | `…-win-x64-framework-dependent.zip` |
| Linux x64 | `…-linux-x64-self-contained.zip` | `…-linux-x64-framework-dependent.zip` |
| Linux Arm64 | `…-linux-arm64-self-contained.zip` | `…-linux-arm64-framework-dependent.zip` |

framework-dependent 版要先裝 [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)，選「.NET Runtime」那一項就夠了，
不用裝 ASP.NET Core Runtime 或 Desktop Runtime。

解壓後先跑一次 doctor：

```bash
./TelegramGeminiBot doctor        # Windows：.\TelegramGeminiBot.exe doctor
```

Release 版是用 Production 環境執行，不會讀 user-secrets。token 和 chat ID 請用環境變數給
（`BotProfiles__0__Token`、`BotProfiles__0__AllowedChatIds__0`），或直接改解壓資料夾裡的 `appsettings.json`。
那份是你自己的副本，只存在你的電腦上。聊天資料庫、`gemini-workspace` 和 `agy-home` 會建在程式旁邊。

執行檔沒有程式碼簽章，第一次執行時 Windows SmartScreen 可能會擋下來，點「其他資訊」再點「仍要執行」即可。
想確認 zip 真的是這個 repo 編譯出來的，可以這樣驗證：

```bash
gh attestation verify TelegramGeminiBot-0.2.0-win-x64-self-contained.zip --repo Zinzan48/TelegramGeminiBot
sha256sum -c SHA256SUMS.txt --ignore-missing
```

## 需求

從原始碼執行需要：

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。.NET 10 是目前的 LTS 版本，支援到 2028-11-14，
  專案就是以它為目標。`dotnet --version` 應該顯示 10.0.x；請裝最新的 patch，安全性修正都靠它進來。
- Node.js，只有 Gemini CLI 後端需要。Gemini CLI 接受 20 以上，但 Node 20 在 2026-04-30 就停止更新了，
  請用目前的 LTS（24 或 26）。`doctor` 看到 Node 20 會提醒。
- agy，只有 Antigravity 後端需要。它是獨立的執行檔，不用裝 Node.js。
- 向 [@BotFather](https://t.me/BotFather) 申請的 bot token。

## 快速開始

```bash
git clone https://github.com/Zinzan48/TelegramGeminiBot.git
cd TelegramGeminiBot

# 1. 檢查環境，缺什麼都會印出安裝指令
dotnet run --project TelegramGeminiBot -- doctor
#    要直接安裝目前設定的 CLI（會先問 y/N）：
dotnet run --project TelegramGeminiBot -- doctor --install

# 2. 秘密值放在 repo 之外（Development 環境才會載入）
dotnet user-secrets --project TelegramGeminiBot set "BotProfiles:0:Token" "<你的 bot token>"
#    用 Gemini CLI，或用 API key 跑 Antigravity：
dotnet user-secrets --project TelegramGeminiBot set "GeminiProfiles:0:GeminiApiKey" "<你的 Gemini API key>"
#    用自己的帳號跑 Antigravity：先執行一次 `agy` 完成登入，再切換 profile：
dotnet user-secrets --project TelegramGeminiBot set "ActiveProfiles:Gemini" "Antigravity"

# 3. 啟動
dotnet run --project TelegramGeminiBot
```

傳訊息給 bot 之後，log 會出現 `Ignored message from chat <id>`。把這個 ID 加進白名單，再重新啟動：

```bash
dotnet user-secrets --project TelegramGeminiBot set "BotProfiles:0:AllowedChatIds:0" "<你的 chat id>"
```

bot 一啟動就會檢查設定的 CLI。沒裝或版本太舊會直接停下來，log 裡附上修正用的指令。

正式環境請改用環境變數，層級和陣列索引都用 `__` 分隔：

```powershell
$env:BotProfiles__0__Token = "<你的 bot token>"
$env:BotProfiles__0__AllowedChatIds__0 = "123456789"
$env:GeminiProfiles__0__GeminiApiKey = "<你的 Gemini API key>"
$env:DOTNET_ENVIRONMENT = "Production"
```

## 指令

| 指令 | 用途 |
|---|---|
| `/help`（`/start` 也可以） | 顯示使用方式。 |
| `/reset` | 清除這個聊天室的對話紀錄。群組裡只有管理員能用。 |
| `/privacy` | 說明訊息會送去哪裡，並附上你的隱私權政策連結（`PrivacyPolicyUrl`）。 |

在群組裡，bot 會引用它回覆的那則訊息，也會告訴 AI 每則訊息是誰傳的（只用名字）。回覆會套用 Telegram 的格式；
Telegram 不接受時改送純文字。

## 設定

設定都在 `TelegramGeminiBot/appsettings.json`，每個欄位的說明見[英文 README 的 Configuration 表格](README.md#configuration)。
這個檔案是範本，秘密值不要寫進去。比較需要注意的幾個：

- `AllowedChatIds` 留空就誰都不回。`AllowAllChats: true` 會開放給所有人，agy 帳號登入模式不能這樣設。
- `CliHome` 是 CLI 專用的狀態資料夾，讓 bot 不去用你個人的設定、記憶、MCP server 和對話紀錄。
  agy 後端預設 `./agy-home`，登入資訊存在系統 keyring，換資料夾後照樣可以用。Gemini CLI 後端預設不隔離，
  設成 `none` 則關掉。底層做法是：Gemini CLI 設 `GEMINI_CLI_HOME`，agy 設 `USERPROFILE`／`HOME`。
- `PolicyPath` 預設擋掉所有工具，模型只能回文字。Gemini CLI 用 `--policy` 帶入，agy 用 `--settings`。
- `WorkingDirectory` 不能指到放 bot 自己檔案的資料夾，啟動時會檢查。
- `OutputFormat` 只對 Gemini CLI 有效，可以設 `text` 或 `json`。其他值（例如 `stream-json`）啟動時就會被擋下。
- `ChatHistory:EncryptionKey` 是 base64 編碼的 32 bytes 金鑰。設了之後，訊息內容和名字會用 AES-256-GCM 加密保存，
  舊資料也會在啟動時一併加密。`doctor` 會產生一把新的給你。金鑰要放在 user-secrets 或 `ChatHistory__EncryptionKey`
  環境變數，不要放進 `appsettings.json`，並另外備份：金鑰遺失，紀錄就讀不回來了。
- `ChatHistory:Enabled` 設成 `false` 就什麼都不存，每則訊息都不帶前文直接回答。
- `PrivacyPolicyUrl` 是你發布的隱私權政策網址，`/privacy` 會顯示它。同一個網址也要設定到 @BotFather。

### 開放給別人用之前

1. 設定 `ChatHistory:EncryptionKey`，或把 `ChatHistory:Enabled` 設成 `false`。
2. 填好 [PRIVACY.template.md](PRIVACY.template.md) 並發布，設定 `PrivacyPolicyUrl`，同一個連結也加到 @BotFather 的 bot 設定裡。
3. 用付費的 Gemini API key，並在 `AllowedChatIds` 列出要服務的聊天室。
4. 執行 `doctor`，上面每一項沒做到它都會提醒。

## 安全性

Telegram 上任何人打的字，最後都會變成你機器上 AI agent 的輸入。所以預設只回白名單裡的聊天室，CLI 拿不到任何工具，
在獨立的工作目錄執行，每個人也有次數限制。威脅模型和回報方式寫在 [SECURITY.md](SECURITY.md)。

群組裡的成員共用同一份對話紀錄，每則訊息會連同傳送者的名字一起存下來（設了 `EncryptionKey` 就加密保存）。

## 開發

```bash
dotnet build TelegramGeminiBot.slnx
dotnet test TelegramGeminiBot.slnx
```

Dependabot 的套件更新會先合進 `develop`。發版時開 PR 把 `develop` 合進 `master`，再在合併 commit 上打 tag，
CI 就會開始編譯 Release。安全性更新例外，會直接進 `master`，之後再合回 `develop`。跟著 .NET 一起發版的套件固定在 10.x。

版本變更請見 [CHANGELOG.md](CHANGELOG.md)。

## 授權

[MIT](LICENSE)
