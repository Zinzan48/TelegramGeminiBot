# TelegramGeminiBot

[![build](https://github.com/Zinzan48/TelegramGeminiBot/actions/workflows/build.yml/badge.svg)](https://github.com/Zinzan48/TelegramGeminiBot/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

> [!IMPORTANT]
> v0.2.0 has breaking changes. The configuration format changed, and an empty `AllowedChatIds` now
> means the bot answers nobody. Separately, Gemini CLI stopped accepting personal Google sign-ins on
> 2026-06-18. Read the [upgrade guide](CHANGELOG.md#upgrading-from-010) before upgrading.

A small .NET 10 worker that connects a Telegram bot to an AI command-line agent:
[Gemini CLI](https://github.com/google-gemini/gemini-cli) or
[Antigravity CLI (`agy`)](https://antigravity.google/docs/getting-started). Each message is sent to the CLI
in headless mode, the answer goes back to Telegram, and the most recent messages in each chat are kept in SQLite
so the bot remembers the conversation.

[繁體中文說明](README.zh-TW.md)

## Choose a backend

| | Gemini CLI | Antigravity CLI, account sign-in | Antigravity CLI, API key |
|---|---|---|---|
| `GeminiProfiles[].Backend` | `GeminiCli` | `Antigravity` | `Antigravity` |
| Authentication | Paid Gemini API key, or Code Assist Standard/Enterprise | Your Google account (OS keyring) | Gemini API key + `AntigravityAuth: GeminiApiKey` |
| Who may use the bot | Anyone you allow | Only you (one private chat) | Anyone you allow |
| Quota | Your API billing | Your personal 5-hour/weekly Antigravity quota | Your API billing |
| Install | `npm install -g @google/gemini-cli` (needs Node.js, see [Requirements](#requirements)) | Windows: `irm https://antigravity.google/cli/install.ps1 \| iex`<br>macOS/Linux: `curl -fsSL https://antigravity.google/cli/install.sh \| bash` | same as account sign-in |

### Terms

Running this bot means accepting the terms of every service it uses. We read the ones below on 2026-12-20.
This is our summary, not legal advice, and the terms can change, so check them before you deploy.

**How the bot calls the CLI.** The bot starts the official `gemini` or `agy` program and never touches its
credentials. Both vendors allow this.

- [Antigravity terms](https://antigravity.google/terms/), clause 6, allow "using the Antigravity CLI in headless
  mode" and "wrapping it with a third-party user interface". The same clause forbids using OAuth tokens outside
  the official runtime, turning agy into "a raw model proxy for an external agent loop", and "sharing, pooling,
  or reselling individual entitlements across multiple users".
- [Gemini CLI's terms page](https://github.com/google-gemini/gemini-cli/blob/main/docs/resources/tos-privacy.md)
  says that reaching the services behind Gemini CLI with third-party software that uses the CLI's OAuth sign-in
  violates Google's terms. Which terms apply depends on how you sign in; with an API key, the Gemini API terms
  apply.

**Who may use your bot.**

| Setup | What the terms say |
|---|---|
| agy with your account, only you | Allowed. |
| agy with your account, other people | Not allowed (Antigravity clause 6(c)). The bot refuses to start unless `AllowedChatIds` holds exactly one private chat. |
| agy with a Gemini API key, several people | The Antigravity terms do not say whether clause 6(c) covers API keys. The Gemini API terms below apply. |
| A Gemini API key (either backend) | [Gemini API terms](https://ai.google.dev/gemini-api/terms) (effective 2026-03-23): you must be 18 or older; the app must not be "directed towards or is likely to be accessed by individuals under the age of 18"; the API is for "professional or business purposes, not for consumer use". |
| Free Gemini API key | Google uses prompts to improve its products and human reviewers may read them; the terms say "Do not submit sensitive, confidential, or personal information". Group messages include members' names, so use a paid key when other people use the bot. |
| Users in the EEA, the UK or Switzerland | Only paid services may be offered to them. |

The Gemini API is [available](https://ai.google.dev/gemini-api/docs/available-regions) in Taiwan, the EEA, the
UK and Switzerland, and not in mainland China or Hong Kong. Google ended personal sign-in for Gemini CLI on
2026-06-18 ([announcement](https://developers.googleblog.com/en/an-important-update-transitioning-gemini-cli-to-antigravity-cli/)).

**What Telegram requires.** The [bot developer terms](https://telegram.org/tos/bot-developers) say every bot
needs a privacy policy that is set up in @BotFather (section 4). Telegram's default
[Standard Bot Privacy Policy](https://telegram.org/privacy-tpa) does not allow sharing user data with third
parties unless the user authorizes it (6.2), and this bot sends messages to Google, so publish your own policy.
[PRIVACY.template.md](PRIVACY.template.md) is a starting point. The terms also require user data to be
"encrypted at rest and stored separately from its encryption key" (4.4a), deleted on request (4.2), and used
only with the user's "explicit, active and revocable consent" (4.3). The bot covers the first two with
`ChatHistory:EncryptionKey` and `/reset`, and tells users where their messages go in `/help` and `/privacy`.
Whether that counts as consent under 4.3 is up to you to judge.

**Google APIs terms.** The [Google APIs Terms of Service](https://developers.google.com/terms) also ask for a
privacy policy that says what you share with Google (3d), and forbid embedding credentials in open-source code
(4b) or suggesting that Google endorses your app (6c).

We could not find Google's current rules on using "Gemini" in a project name: the trademark guideline pages we
tried have moved or no longer exist.

## Disclaimer

TelegramGeminiBot is an independent, unofficial project. It is not affiliated with, sponsored by or endorsed by
Google or Telegram. Gemini and Antigravity are trademarks of Google LLC; Telegram is a trademark of Telegram
Group Inc. The names only describe what the software connects to.

Whoever runs an instance of the bot is responsible for following the terms above, for the people they let use
it, and for what the AI says through it. The Antigravity terms (clause 4) put responsibility for an AI agent's
actions on its user. AI answers can be wrong or offensive; do not rely on them for medical, legal, financial or
other professional advice.

The software is provided "as is", without warranty of any kind, under the [MIT License](LICENSE).

### What has been tested

agy 1.5.9, on 2026-11-15. Asked to read a file containing a fake token, it replied
`Permission denied for read_file: Matches user-configured deny rule`. With the default `CliHome` the sign-in
kept working and the conversation did not appear in the personal agy history. agy updates itself, so run
`doctor` after an update. The Gemini CLI backend was not tested end to end for this release.

## Download a release

Every [release](https://github.com/Zinzan48/TelegramGeminiBot/releases) has six zips, built by GitHub Actions from
the tagged commit:

| Platform | Includes .NET (zip about 32 MB) | Needs the .NET 10 Runtime (zip about 2.5 MB) |
|---|---|---|
| Windows x64 | `…-win-x64-self-contained.zip` | `…-win-x64-framework-dependent.zip` |
| Linux x64 | `…-linux-x64-self-contained.zip` | `…-linux-x64-framework-dependent.zip` |
| Linux Arm64 | `…-linux-arm64-self-contained.zip` | `…-linux-arm64-framework-dependent.zip` |

The framework-dependent zips need the [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). The
plain ".NET Runtime" is enough; the ASP.NET Core and Desktop runtimes are not needed.

Unzip it and run the doctor first:

```bash
./TelegramGeminiBot doctor        # Windows: .\TelegramGeminiBot.exe doctor
```

A release build runs in the Production environment and does not read user-secrets. Give it the token and chat
IDs as environment variables (`BotProfiles__0__Token`, `BotProfiles__0__AllowedChatIds__0`), or edit the
`appsettings.json` in the unzipped folder, which is your own copy and never leaves your machine. The chat
database, `gemini-workspace` and `agy-home` are created next to the program.

The executables are not code-signed, so Windows SmartScreen may stop the first run; click "More info", then "Run
anyway". To check that a zip came from this repository's build:

```bash
gh attestation verify TelegramGeminiBot-0.2.0-win-x64-self-contained.zip --repo Zinzan48/TelegramGeminiBot
sha256sum -c SHA256SUMS.txt --ignore-missing
```

## Requirements

To run from source you need:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). .NET 10 is the current LTS release, supported
  until 2028-11-14, and the project targets it. `dotnet --version` should print 10.0.x; install the latest patch,
  since that is how security fixes arrive.
- Node.js, for the Gemini CLI backend only. Gemini CLI accepts 20 or later, but Node 20 stopped getting updates on
  2026-04-30, so pick a current LTS line (24 or 26). `doctor` warns if it finds Node 20.
- agy, for the Antigravity backend only. It is a standalone program and does not need Node.js.
- A bot token from [@BotFather](https://t.me/BotFather).

## Quick start

```bash
git clone https://github.com/Zinzan48/TelegramGeminiBot.git
cd TelegramGeminiBot

# 1. Check prerequisites. Prints install commands for anything missing.
dotnet run --project TelegramGeminiBot -- doctor
#    Install the configured CLI interactively (asks y/N first):
dotnet run --project TelegramGeminiBot -- doctor --install

# 2. Store secrets outside the repo (loaded in the Development environment)
dotnet user-secrets --project TelegramGeminiBot set "BotProfiles:0:Token" "<your-bot-token>"
#    Gemini CLI, or Antigravity with an API key:
dotnet user-secrets --project TelegramGeminiBot set "GeminiProfiles:0:GeminiApiKey" "<your-gemini-api-key>"
#    Or use Antigravity with your account: run `agy` once to sign in, then select that profile:
dotnet user-secrets --project TelegramGeminiBot set "ActiveProfiles:Gemini" "Antigravity"

# 3. Run
dotnet run --project TelegramGeminiBot
```

When you message the bot, it logs `Ignored message from chat <id>`. Put that ID into the allow-list and restart:

```bash
dotnet user-secrets --project TelegramGeminiBot set "BotProfiles:0:AllowedChatIds:0" "<your-chat-id>"
```

The bot checks the configured CLI when it starts. If the CLI is missing or too old, it stops right away and
logs the command that fixes it.

In production, use environment variables. `__` separates sections and array indexes:

```bash
export BotProfiles__0__Token="<your-bot-token>"
export BotProfiles__0__AllowedChatIds__0="123456789"
export GeminiProfiles__0__GeminiApiKey="<your-gemini-api-key>"
export DOTNET_ENVIRONMENT=Production
```

## Commands

| Command | What it does |
|---|---|
| `/help` (also `/start`) | Shows how to use the bot. |
| `/reset` | Clears this chat's history. In groups, only admins can use it. |
| `/privacy` | Says where messages go and links your privacy policy (`PrivacyPolicyUrl`). |

In groups, the bot quotes the message it answers and tells the AI each sender's first name. Replies use Telegram
formatting; if Telegram rejects it, the reply is sent as plain text.

## Configuration

All settings live in `TelegramGeminiBot/appsettings.json`. That file is a template, so do not put secrets in it.

### `BotProfiles[]`

| Key | Default | Description |
|---|---|---|
| `Name` | `Main` | Profile chosen by `ActiveProfiles:Bot`. One active profile per process. |
| `Token` | unset | Bot token. Use user-secrets or environment variables. |
| `Username` | value from Telegram | Bot username without `@`, used for group mentions. |
| `AllowedChatIds` | `[]` | Chats the bot answers. Empty means none. |
| `AllowAllChats` | `false` | Answer every chat. Anyone who finds the bot can spend your quota. Not allowed with agy account sign-in. |
| `GroupMentionRequired` | `true` | In groups, answer only when mentioned or addressed by `/cmd@bot`. |
| `MaxRequestsPerUserPerMinute` | `10` | Per-user rate limit. `0` disables it. |
| `PrivacyPolicyUrl` | unset | Your published privacy policy, shown by `/privacy`. Set the same URL in @BotFather. |
| `AllowedUpdates` | `["Message"]` | Telegram update types to poll. |

### `GeminiProfiles[]`

| Key | Default | Description |
|---|---|---|
| `Name` | `Default` / `Antigravity` | Profile chosen by `ActiveProfiles:Gemini`. |
| `Backend` | `GeminiCli` | `GeminiCli` or `Antigravity`. |
| `AntigravityAuth` | `Account` | `Account` (owner-only) or `GeminiApiKey`. Used only by the Antigravity backend. |
| `GeminiApiKey` | unset | Passed as `GEMINI_API_KEY`. Use user-secrets or environment variables. |
| `ExecutablePath` | `gemini` / `agy` | Looked up on PATH. On Windows `gemini` also finds `gemini.cmd`. |
| `Model` | CLI default | Passed as `--model`. |
| `WorkingDirectory` | `./gemini-workspace` | Where the CLI runs. Must not contain the bot's own files. |
| `CliHome` | `./agy-home` for agy, unset for Gemini CLI | Separate state folder, so the bot does not use your personal CLI configuration, memory, MCP servers or history. `none` turns it off. agy's account sign-in is kept in the OS keyring and keeps working. |
| `PolicyPath` | per backend | Deny-all tool policy (`--policy` for Gemini CLI, `--settings` for agy). `none` disables it (not recommended). |
| `OutputFormat` | `text` | Gemini CLI only. `text` or `json` (the bot reads the `response` field). Other values stop the bot at startup. |
| `PromptTimeoutSeconds` | `120` | The CLI is killed after this long. |
| `MaxConcurrentProcesses` | `2` | CLI processes at once across all chats. Always 1 for agy account sign-in. |

### `ChatHistory`

| Key | Default | Description |
|---|---|---|
| `Enabled` | `true` | `false` stores nothing; every message is answered without earlier context. |
| `DatabasePath` | `data/chat-history.db` | SQLite file. Ignored by git. |
| `MaxMessages` | `20` | Messages kept and sent as context per chat. |
| `EncryptionKey` | unset | Base64 32-byte key. Message text and names are then stored with AES-256-GCM, and existing rows are encrypted at startup. `doctor` prints a new key. Keep it in user-secrets or `ChatHistory__EncryptionKey`, not in `appsettings.json`, and keep a copy: without it the history cannot be read. |

### Before you open the bot to others

1. Set `ChatHistory:EncryptionKey`, or set `ChatHistory:Enabled` to `false`.
2. Fill in [PRIVACY.template.md](PRIVACY.template.md), publish it, set `PrivacyPolicyUrl`, and add the same link
   to your bot's settings in @BotFather.
3. Use a paid Gemini API key, and list the chats you serve in `AllowedChatIds`.
4. Run `doctor`. It warns about each of these.

## Security

Whatever Telegram users type becomes input to an AI agent on your machine. By default the bot answers only
allow-listed chats, the CLI gets no tools, it runs in its own working directory and each user is rate limited.
[SECURITY.md](SECURITY.md) has the threat model and explains how to report a vulnerability.

Everyone in a group chat shares that group's conversation history, stored with each sender's first name
(encrypted when `EncryptionKey` is set).

## Development

```bash
dotnet build TelegramGeminiBot.slnx
dotnet test TelegramGeminiBot.slnx
```

Dependency updates from Dependabot land on `develop`. A release merges `develop` into `master` through a pull
request and tags the merge commit, which starts the release build. Security updates are the exception: they go
straight to `master` and get merged back into `develop` afterwards. Packages versioned with .NET stay on 10.x.

See [CHANGELOG.md](CHANGELOG.md) for release notes.

## License

[MIT](LICENSE)
