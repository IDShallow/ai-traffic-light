# AI Traffic Light · AI 状态红绿灯

中文 · [English](#english)

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-informational)
![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.x-512BD4)
![No telemetry](https://img.shields.io/badge/telemetry-none-success)

> 一个常驻桌面最上层的 Windows 小工具：用红绿灯显示本机 **Claude Code / Codex / DeepSeek Harness**
> 会话的当前状态，在某个会话**需要你回答 / 已完成 / 出错**时提醒你；不在电脑边时可推送到
> **Qmsg 酱（QQ）/ 飞书 / SMTP 邮件**。
> 支持总览窗、暂离模式、隐私模式、自定义通知模板、托盘与开机自启。
>
> An always-on-top Windows tray app that shows the live status of local **Claude Code,
> Codex and DeepSeek Harness** sessions as a traffic light, with optional phone push
> (Qmsg / Feishu / SMTP) when you are away.

| 主窗口（隐私模式） | 总览窗（隐私模式） |
|---|---|
| ![](docs/screenshots/main.png) | ![](docs/screenshots/overview.png) |

| 设置 · 外部通知页签（Qmsg 推荐 / 飞书 / SMTP） |
|---|
| ![](docs/screenshots/settings-external.png) |

## 项目状态

当前版本 **v0.6.0**（2026-12-17，[Release v0.6.0](../../releases/tag/v0.6.0)）：
Claude Code / Codex / DeepSeek Harness 多来源监控，外部通知（Qmsg 酱 / 飞书 / SMTP，
4 级内容分级 + 优先级降级 + 自定义模板 + 配置导出导入），
含安装包、覆盖升级、软件内更新、隐私模式与 GitHub Actions 自动发布。
最新下载见 [Releases](../../releases)。

## 功能

- **多来源**：同屏监控 **Claude Code / Codex CLI / DeepSeek Harness**；每行带来源徽标
  （CLD / CDX / DSH），设置里可以分别关闭某个来源。
- **一眼看全**：顶部一盏三色灯 + 会话列表；红=有人等你，黄=工作中，绿=都空闲，品红=出错。
- **逐会话查看**：每行显示标题、状态、项目名、最后活动时间；点开可看最后提问/回复、
  待办进度、模型、会话 ID、工作目录，并支持「复制会话 ID / 打开目录 / 跳到会话」。
- **跳到会话**：双击一行。Claude Code 在 VSCode 里会**直接选中/打开对应的会话标签页**
  （标签没开会用扩展的 deep link 先打开）；Claude 桌面端里会**直接选中侧边栏里的对应会话**；
  Codex 会**直接打开 ChatGPT/Codex 桌面端里的对应会话**；DeepSeek Harness 会在左侧会话列表里
  **选中对应会话**；终端里的 Claude 会话则激活宿主窗口。跳转成功后主窗口会自动收进托盘
  （可在设置里关掉），总览窗口保持不动。
- **快捷回答**：会话等待回答时，详情里直接列出问题与选项；点一下把选项预填到会话输入框，
  按 Enter 发送（Claude Code / VSCode；隐私模式下不显示问题与选项）。
- **总览窗**：每个会话一个小格子；非隐私模式下显示会话标题（没有标题时用会话名），
  隐私模式显示「会话 N」；单击选中并打开主窗口，双击直接跳到该会话。
- **多显示器 / 每屏缩放**：窗口留在自己所在的屏幕上；拖到缩放比例不同的副屏时，
  字号和布局按该屏 DPI 重算，不发虚、也不会被拉回主屏。
- **选择监控的对话**：设置里可以勾选要监控的会话（默认全选）；取消的会话会从列表、
  总览和提醒里隐藏，新会话默认勾选。
- **界面缩放**：可跟随系统，也可以手动选 100% / 125% / 150% / 175% / 200%；
  设置页内容可滚动，小屏幕上也能完整操作。
- **设置页签**：设置页顶部有「常规 / 外部通知 / 更新·钩子 / 监控来源」四个页签，
  每页顶部有一句说明与相关入口链接，内容过长时仍可滚动。
- **提醒**：进入「需要你回答 / 已完成 / 出错」时弹托盘气泡 + 提示音；只在状态跳变时提醒，
  点气泡直接打开并选中该会话。
- **外部通知（可选）**：不在电脑边时可按优先级把状态变化推送到 **Qmsg 酱（QQ，推荐）/ 飞书群机器人 / SMTP 邮件**；
  4 级内容分级（隐私模式强制只发「仅状态」；仅状态时附带所有对话的当前状态汇总）；
  「暂离」按钮同时出现在主窗口标题栏、总览窗、托盘菜单和设置页（配合锁屏/休眠/屏保自动识别）；
  可选择锁屏/休眠/屏保时即使关闭总开关也推送；支持完整自定义通知模板与电脑名开关。配置可导出 / 导入，方便换电脑。
- **隐私模式**：隐藏对话标题、项目名、提问、回复、目录和通知文案，只保留状态。
- **托盘常驻**：关闭窗口只是收进托盘；双击托盘图标再打开。
- **开机自启**：安装器可勾选，设置里也能随时开关。
- **安装与更新**：单文件安装包，支持首次选目录、覆盖升级和软件内更新；免安装版直接替换
  exe 更新（不写注册表、不建快捷方式）。有新版本时「设置」按钮显示红点，设置页也会提示；
  自动检查可关闭，检查频率可选（1/3/6/12/24 小时）。
- **项目主页**：设置页和托盘菜单里有 GitHub 地址——如果它帮到了你，欢迎给个 ⭐ Star；
  有问题也欢迎提 Issue。

## 安装

从 [Releases](../../releases) 下载 `ClaudeTrafficLightSetup.exe`：

1. 双击运行，选择安装目录（默认 `%LOCALAPPDATA%\Programs\ClaudeTrafficLight`，**不需要管理员权限**）；
2. 勾选是否创建桌面快捷方式、是否开机自启、是否安装完成后运行；
3. 安装完成后从桌面或开始菜单启动。

**覆盖升级**：直接运行新版本安装包即可，会沿用原安装目录，设置、钩子、开机自启都会保留。

**卸载**：Windows「设置 → 应用」里卸载，或运行安装目录下的 `uninstall.exe --uninstall`。
卸载会移除程序目录、快捷方式、注册表和本程序安装的 Claude 钩子；`%APPDATA%\ClaudeTrafficLight`
里的设置会保留，方便重装后沿用。

不想安装也可以直接运行 `ClaudeTrafficLight.exe`（免安装版）。

## 使用

### 红绿灯含义

| 颜色 | 含义 |
|---|---|
| 🔴 红 | 有会话正在等你回答（权限确认、选择、提问） |
| 🟠 黄 | 有会话正在工作 |
| 🟢 绿 | 有会话已完成 / 空闲 |
| 🟣 品红 | 有会话出错 |
| ⚪ 灰 | 已结束 |

### 精确状态（可选）

默认通过 Claude Code 自己的会话注册表判断「忙 / 空闲」。若想精确知道
「刚需要你回答 / 刚做完 / 刚出错」的瞬间，打开「设置 → 安装钩子」：

- 给 `~/.claude/settings.json` 加 6 个生命周期钩子（先备份、只增不改、可一键卸载）；
- 已经开着的会话需要重开一次才会生效；
- 不装也完全可用，只是提醒文案会粗一些。

> 钩子只用于 Claude Code。Codex 和 DSH 直接读各自的会话记录判断状态，不需要装东西。

### 隐私模式

「设置 → 隐私模式」或托盘右键开关。开启后：

- 列表只显示「来源 + 序号」（`Claude 1` / `Codex 1` / `DSH 1`），不显示标题和项目名；
- 详情不显示最后提问 / 回复 / 工作目录；
- 不显示待回答的问题与选项（快捷回答）；
- 总览窗只显示「会话 N」与状态；
- 托盘通知只显示「有会话需要你回答 / 已完成 / 出错」。

隐私模式是**显示层**开关：程序仍然在本地读取会话状态，但**不联网、不上传**。

### 外部通知（可选）

默认只在电脑边弹本机托盘气泡；不在电脑边时可通过外部渠道提醒。打开「设置 → 外部通知」页签配置。

**不在电脑边 / 在电脑边**：
- 在电脑边只弹本机气泡，不消耗外部渠道额度。
- 不在电脑边：主窗口标题栏、总览窗口、托盘菜单和设置页都有 **「暂离」** 按钮可手动切换；
  锁屏、休眠/睡眠、屏保会自动判定为不在电脑边。
- **外部推送**总开关；**锁屏/休眠/屏保时自动推送（即使总开关关闭）** 可让锁屏/休眠期间仍推送。

**推荐方案：Qmsg 酱（QQ）** —— 无需认证费，设置最少：

1. 打开 [qmsg.zendee.cn](https://qmsg.zendee.cn/)，用 QQ 登录，在控制台复制 **API Key**；
2. 用 QQ 扫码把机器人加为好友，并把 Key 发给机器人完成绑定；
3. 回到本程序「设置 → 外部通知」，勾选 **Qmsg 酱（QQ·推荐）**，粘贴 Key，点 **发送测试**；
4. 勾选 **外部推送**；人离开电脑时点一下「暂离」或直接锁屏即可。

> Qmsg 限制：每条最长 1800 字，每日 500 条，同一 Key 每 3 秒 1 条；
> 平台会检测违规内容，程序已自动把链接 / IPv4 / 长数字串替换成占位词，建议配合较低内容级别（仅状态/标准）。

**其他渠道**（在设置页各自勾选启用，可同时启用多个）：
- 飞书群机器人：需要先建一个群，在群设置 → 群机器人 → 添加自定义机器人 → 复制 Webhook；
  建议在机器人安全设置开启「签名校验」并把密钥填到设置页。
- SMTP 邮件：先选「邮箱类型」（QQ / 163 / 126 / Gmail / Outlook）自动填服务器与端口，
  然后填账号、授权码（QQ/163/126 在邮箱设置里开启 SMTP 后生成，不是登录密码）、收件人即可；
  也可选「自定义」手动填服务器和端口（465=SSL，587=STARTTLS）。

**优先级与内容级别**：
- 默认推荐顺序 **Qmsg 酱 → 飞书 → SMTP**（新安装）；已有配置可在「渠道优先级」用上移/下移调整。
  发送时按顺序依次尝试，前一个失败/超时自动换下一个，成功即停。
- **内容级别**（1~4）：
  - **仅状态**：不显示标题/项目/内容；附带 `📊 当前对话（N）` 列出所有对话的当前状态
    （如 `Claude 1 · 需要你回答`、`Codex 1 · 工作中`，不含标题）；
  - **标准**：+ 会话标题、项目名；
  - **详细**：+ 摘要（完成=摘要，出错=错误信息）；
  - **完整**：+ 待回答问题、选项、最后提问。
  隐私模式开启时强制只发送「仅状态」，且不附带电脑名。
- 触发类型复用「需要你回答 / 完成 / 出错」三个提示开关。
- **通知文本**（三个渠道统一纯文本，首行带状态灯）：
  ```text
  🔴 需要你回答 · 修复登录 bug
  Claude · my-app

  💬 摘要：...
  ❓ 问题（权限请求）：是否允许修改 package.json？
  选项：① 允许　② 拒绝　③ 始终允许
  💭 最后提问：帮我加个重试逻辑

  🕒 12-17 14:32 · MY-PC
  ```
- **自定义模板**：「设置 → 外部通知 → 通知模板」可编辑整个正文模板（留空/「恢复默认」使用内置模板）。
  支持占位符：`{emoji} {status} {provider} {title} {project} {summary} {question} {options} {lastPrompt} {time} {host} {sessionId}`，
  以及组合块：`{headline} {metaLine} {summaryLine} {questionLine} {optionsLines} {lastPromptLine} {allStatusBlock} {footerLine}`；
  某行占位符展开为空时整行自动省略。SMTP 邮件主题按 `[需要你回答] Claude · 会话标题` 自动生成。
- **电脑名**：`通知底部显示电脑名` 开关默认开；隐私模式下自动隐藏，方便区分多台电脑。
- 外发内容会经过 Qmsg 酱 / 飞书 / 你的邮箱服务商；密钥只保存在本机设置文件，不写入日志。

### 配置导出 / 导入

「设置」底部的「导出配置… / 导入配置…」可把可移植设置（通知渠道、密钥、优先级、监控来源、
隐私等）导出为 JSON，在另一台电脑导入。窗口位置/尺寸、钩子状态等本机状态不会被覆盖；
导入前会自动备份当前 `settings.json`。

⚠ 导出的配置文件包含明文 Webhook / Key / SMTP 授权码，请妥善保管。

## 检查更新

「设置 → 当前版本 → 检查更新」会读取更新源清单，发现新版本后依次：

1. 显示版本号与更新说明，确认后下载；
2. 校验 SHA256（清单里给了才校验）；
3. 调用安装包静默覆盖安装；
4. 自动重启。

官方发布版默认使用本仓库 Release 里的 `latest.json`。也可以自己配置：
`%APPDATA%\ClaudeTrafficLight\update.json` 或程序目录 `update.json`：

```json
{ "feedUrl": "https://your.server/claude-traffic-light/latest.json" }
```

清单格式：

```json
{
  "version": "0.2.1",
  "url": "https://your.server/ClaudeTrafficLightSetup.exe",
  "sha256": "可选；填了必须匹配",
  "notes": "更新说明",
  "mandatory": false
}
```

发版时运行 `tools\make-feed.ps1 -Url "<下载地址>" -Notes "<说明>"` 生成 `dist\latest.json`。

## 数据来源与隐私

程序只读取本机 AI 编程助手的运行数据，**不修改**（安装 Claude 钩子除外，且可卸载）：

| 来源 | 用途 |
|---|---|
| `%USERPROFILE%\.claude\sessions\<pid>.json` | Claude：有哪些会话活着、忙 / 等 / 空闲、工作目录 |
| `%USERPROFILE%\.claude\projects\<slug>\<sessionId>.jsonl` | Claude：AI 标题、最后提问/回复、待办进度、API 错误 |
| 安装钩子后的 `Notification / Stop / ...` 事件 | Claude：精确捕捉「刚需要你回答 / 刚做完 / 刚出错」 |
| `%USERPROFILE%\.codex\sessions\**\rollout-*.jsonl` + `session_index.jsonl` + `state_*.sqlite` / `thread_history_*.sqlite` | Codex：会话状态、标题、最后提问/回复 |
| `%USERPROFILE%\.dsh\storages\session_projcache\sessions\*.json` | DSH：状态、标题、最后一轮问答 |

- **无遥测、无账号、无云端**；默认网络请求只有检查更新：启动后 5 秒一次、之后按设置的间隔
  （1/3/6/12/24 小时，默认 6；可在设置里关闭「自动检查更新」），以及手动点「检查更新」时的
  更新源请求。开启外部通知后，状态变化会按你的配置发往飞书 / Qmsg 酱或你填写的 SMTP 服务器，
  内容受「内容级别」与隐私模式控制。
- 设置存放在 `%APPDATA%\ClaudeTrafficLight`，日志在 `%LOCALAPPDATA%\ClaudeTrafficLight`。
- 本项目与 Anthropic 无关；「Claude」是 Anthropic, PBC 的商标。

## 已知限制

- 只支持 Windows 10 / 11（依赖 .NET Framework 4.x，系统自带，无需安装运行时）。
- Claude：「等待你回答」在未安装钩子时依赖会话注册表状态；某些权限模式（如 auto）可能不弹出确认框。
- Codex：压缩后的 rollout（`.jsonl.zst`）不解析；新版桌面端的实时状态从
  `state_*.sqlite` / `thread_history_*.sqlite` 读取，rollout 仅作兼容回退。
- DeepSeek Harness：只在桌面端运行时显示其会话；关闭后按「已结束」处理（可在设置里打开显示）。
- 跳转：Claude Code 能精确选中会话标签；Codex 会直接打开桌面端对应会话；DSH 目前只激活宿主窗口。
- 快捷回答目前只适用于 Claude Code（VSCode）：点选项会预填到输入框，发送仍由用户按 Enter；
  Codex / DSH 提供「复制选项 + 跳到会话」。
- 托盘气泡是否显示为通知中心消息，取决于 Windows 通知设置。
- 外部通知需要本机联网；系统真正进入睡眠时本机进程暂停，睡眠期间不会产生或推送通知
  （锁屏、屏保、睡眠前后的监听仍按规则处理）。
- 飞书群机器人有频率限制；Qmsg 酱为第三方服务（每日 500 条、同一 Key 3 秒 1 条，会检测违规内容，
  链接 / IP / 长数字串会自动替换）；SMTP 发信取决于邮箱服务商（QQ/163/126 需填授权码，
  邮件可能被判为垃圾邮件）。多个渠道按优先级降级，失败时只记日志不弹窗。
- 界面语言目前为中文。

## 构建

环境：Windows + .NET Framework 4.x（系统自带 `csc.exe`），**无 NuGet、无第三方依赖**。

```cmd
tools\build.cmd
```

产物在 `dist\`：

| 文件 | 说明 |
|---|---|
| `ClaudeTrafficLight.exe` | 主程序（免安装版） |
| `ClaudeTrafficLightSetup.exe` | 安装包（内嵌主程序） |
| `app.ico` | 图标 |

源码结构：

```
src/     主程序（WinForms / C# 5）
setup/   安装器（安装 / 升级 / 卸载 / 静默 / 提权）
tools/   构建脚本、图标生成、发版清单
```

CI：`.github/workflows/build.yml` 每次推送构建；`.github/workflows/release.yml` 在推送
`v*` 标签时构建并发布 Release（含安装包与 `latest.json`）。

## 参与贡献

欢迎提 Issue / PR。请保持：

- C# 5 语法（编译器是 .NET Framework 自带的 `csc.exe`）；
- 零第三方依赖；
- 改完跑一次 `tools\build.cmd`，确保 `BUILD OK`。

## License

GNU General Public License v3.0，见 [LICENSE](LICENSE)。

Copyright (C) 2026 IDShallow

---

## English

**AI Traffic Light** is a small always-on-top Windows app that watches your local
**Claude Code, Codex, and DeepSeek Harness** sessions and shows their live status as a
traffic light. (The window title is “AI 状态红绿灯” because it now covers multiple agents.)

### Features

- One aggregated traffic light plus a session list (title, provider, state, project, last activity).
- **Multi-source**: Claude Code, Codex CLI and DeepSeek Harness in one list; provider badges
  (CLD / CDX / DSH) and per-provider toggles in settings.
- Click a row for the last prompt/reply, todo progress, model, session id and working
  directory; copy the session id, open the folder, or jump.
  Claude Code jumps **straight to that conversation's tab in VS Code**; Codex and DSH
  currently focus their host window.
- A compact overview window with one tile per session.
- Tray balloon + sound when a session needs input, finishes, or fails; click to jump.
- **External notifications (optional)**: when you are away (manual away mode — toggle in
  the main header / overview window / tray — or screen locked / screensaver / suspended),
  push state changes to **Qmsg (QQ, recommended)**, Feishu group bot webhook, or SMTP
  email. Unified plain-text notification with traffic-light emoji, per-kind labels,
  configurable content level (1–4; level 1 also lists every active conversation's status;
  privacy mode forces minimal status only), reorderable channel priority with automatic
  failover (first success stops), optional override for locked/suspended even when the
  master switch is off, a computer-name footer toggle, a full custom template editor with
  placeholders, and config export/import across computers.
- **Settings tabs**: General / External notifications / Updates & hooks / Monitor sources,
  each with an inline explanation and provider setup hints (e.g. three-step Qmsg guide).
- **Privacy mode**: hides conversation titles, prompts, replies, paths and notification
  text, leaving only statuses (aliases look like `Claude 1`, `Codex 1`, `DSH 1`).
- Tray icon, optional start-at-login, installer with in-place upgrades and in-app updates.

### Install

Download `ClaudeTrafficLightSetup.exe` from [Releases](../../releases) and run it.
The default install directory is `%LOCALAPPDATA%\Programs\ClaudeTrafficLight` and does
not require administrator rights. Running a newer installer upgrades in place and keeps
your settings, hooks and auto-start preference.

Uninstall from Windows *Apps & features*, or run `uninstall.exe --uninstall` in the
install directory. `%APPDATA%\ClaudeTrafficLight` (settings) is intentionally kept.

### How it works

It reads, read-only:

- `%USERPROFILE%\.claude\sessions\<pid>.json` — live Claude sessions and their state;
- `%USERPROFILE%\.claude\projects\<slug>\<sessionId>.jsonl` — Claude titles, last messages,
  todo progress and API errors (incremental tail reads; files can be 100 MB+);
- `%USERPROFILE%\.codex\sessions\**\rollout-*.jsonl`, `session_index.jsonl`, and
  `state_*.sqlite` / `thread_history_*.sqlite` — Codex state and titles (compressed
  `.jsonl.zst` rollouts are not parsed; the SQLite stores carry live state for the
  newer desktop app);
- `%USERPROFILE%\.dsh\storages\session_projcache\sessions\*.json` — DeepSeek Harness
  state, title and last turn.

Optionally it installs six Claude Code lifecycle hooks (with a backup, additive only,
one-click removal) to catch the exact moments a session starts waiting, finishes or fails.

### Privacy

No telemetry, no accounts, no cloud. By default the only network request is the update
check you trigger yourself. If you enable external notifications, state changes are sent
to the Feishu / Qmsg / SMTP endpoints you configure, limited by the content level and
privacy mode. Privacy mode only affects display on the local machine; without external
notifications enabled, data never leaves the machine.

### Build

Windows + .NET Framework 4.x (`csc.exe` is part of the OS). No NuGet, no third-party
dependencies.

```cmd
tools\build.cmd
```

Outputs go to `dist\`. CI builds on every push and publishes a GitHub Release (installer
+ `latest.json`) when a `v*` tag is pushed.

### License

GPL-3.0. Copyright (C) 2026 IDShallow.

This project is not affiliated with Anthropic. “Claude” is a trademark of Anthropic, PBC.
