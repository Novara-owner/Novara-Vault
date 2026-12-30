<h1 align="center">Novara</h1>

<p align="center"><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a></p>

<p align="center">
  <a href="https://www.bestpractices.dev/projects/15308"><img alt="OpenSSF Best Practices: passing" src="https://www.bestpractices.dev/projects/15308/badge"></a>
  <a href="https://github.com/Novara-owner/Novara-Vault/actions/workflows/ci.yml"><img alt="CI: passing" src="https://github.com/Novara-owner/Novara-Vault/actions/workflows/ci.yml/badge.svg"></a>
  <a href="https://github.com/Novara-owner/Novara-Vault/blob/main/LICENSE.md"><img alt="License: MIT" src="https://img.shields.io/github/license/Novara-owner/Novara-Vault"></a>
  <a href="https://github.com/Novara-owner/Novara-Vault/releases"><img alt="Latest release" src="https://img.shields.io/github/v/release/Novara-owner/Novara-Vault"></a>
  <a href="https://github.com/Novara-owner/Novara-Vault/releases"><img alt="Release date" src="https://img.shields.io/github/release-date/Novara-owner/Novara-Vault"></a>
</p>

<p align="center">
  <a href="https://github.com/Novara-owner/Novara-Vault/commits/main"><img alt="Last commit" src="https://img.shields.io/github/last-commit/Novara-owner/Novara-Vault"></a>
  <a href="https://github.com/Novara-owner/Novara-Vault/graphs/commit-activity"><img alt="Commit activity" src="https://img.shields.io/github/commit-activity/m/Novara-owner/Novara-Vault"></a>
  <a href="https://github.com/Novara-owner/Novara-Vault"><img alt="Code size" src="https://img.shields.io/github/languages/code-size/Novara-owner/Novara-Vault"></a>
  <a href="https://github.com/Novara-owner/Novara-Vault"><img alt="Top language" src="https://img.shields.io/github/languages/top/Novara-owner/Novara-Vault"></a>
</p>

<p align="center">
  <a href="https://hub.docker.com/r/novaraxin/novara-sync"><img alt="Docker pulls" src="https://img.shields.io/docker/pulls/novaraxin/novara-sync"></a>
  <a href="https://hub.docker.com/r/novaraxin/novara-sync"><img alt="Docker image size" src="https://img.shields.io/docker/image-size/novaraxin/novara-sync"></a>
  <img alt="Platform: Windows 10 2004+ | x64" src="https://img.shields.io/badge/platform-Windows%2010%202004%2B%20%7C%20x64-blue">
  <img alt="Runtime: .NET 10 | WinUI 3" src="https://img.shields.io/badge/.NET-10%20%7C%20WinUI%203-512BD4">
  <img alt="Releases: SHA-256 + SPDX SBOM" src="https://img.shields.io/badge/releases-SHA--256%20%2B%20SPDX%20SBOM-green">
</p>

<p align="center">
  <img src="images/English-WelcomePage-v14.png" alt="Novara welcome page" width="720" />
</p>

---

Novara is a **local-first personal data control layer, for you and for your AI**, built with C# and WinUI 3. It is not a password manager, and it is not a note-taking app: both you and your AI can use the data, but only you hold the keys.

Your data lives on your own machine in a single encrypted database, **with no cloud uploads, no telemetry, and no account registration**, and it works fully offline. When you need to take it somewhere, data can travel with you as an **encrypted snapshot** you can read anywhere, or it can **sync across devices through a server you host yourself**, with no account and no official cloud; the server only ever handles ciphertext, and the plaintext never leaves your control. Your AI reaches the same data through a permission-checked MCP interface, and you decide exactly how far that access goes.

Today this layer works as memos (with built-in API-key detection), a program and script launcher, a task board, desktop sticky notes, and rich-text records, together with Novara Space (a separate, password-protected place for sealed files and time capsules). All of it ships in one fast, native Windows application. Data is stored in a portable single-file database under `%LocalAppData%\Novara\`, optionally protected by **AES-256-GCM authenticated encryption** with a password of 6 to 64 characters.

> **System requirements (2026):** Windows 10 version 2004 (build 19041) or later, x64. **Windows 10 reached end of support on 14 October 2025.** Novara still installs and runs on it, but no further Windows 10 security updates are promised. Use a supported Windows release to keep the operating system maintained.

---

## Security and the Privacy Lock

Optional password protection based on **AES-256-GCM authenticated encryption**. Once enabled, the entire database is encrypted at rest: without the correct password, no memo, path, todo, sticky note, or record can be read.

Passwords may be **6 to 64 characters** and are never stored in plaintext. Only a salted, versioned password hash is kept locally (PBKDF2-SHA256, 3,000,000 iterations), and the database key is derived with **Argon2id** (64 MiB, three passes). GCM provides **authenticated encryption**: any tampering with the encrypted file is caught by the cryptographic tag, and damaged or modified data is reported instead of being silently misread. The KDF parameters and salt are stored in a self-describing header, with a SHA-256 integrity checksum that can be verified before unlocking.

There is no backdoor, no recovery mechanism, and no cloud dependency. If you forget the password, the only way forward is to wipe the database and start over.

Additional protections:

- **Windows Hello unlock**: biometrics or PIN
- **Automatic locking**: on demand (**Ctrl+Shift+L**), after an idle timeout you choose, or when Windows locks the session
- **Brute-force protection**: five consecutive failures lock the database for 30 minutes; the counter and lock state persist across restarts and use a monotonic clock to resist system-time rollback
- **Lock screen hardening**: follows the system theme, covers the whole application, and clears input when the window loses focus

<p align="center">
  <img src="images/English-UnlockPage-v13.png" alt="Privacy lock screen" width="720" />
</p>

## Memo Manager

The home page that holds every memo, and the central hub of Novara. Organize entries into custom groups, star or pin the ones you need often, and move entries between groups from the context menu.

Eight built-in entry types cover most everyday cases:

- **Email**: address and password
- **Account**: account name and password
- **API Key**: key and endpoint URL; the model list is maintained from the card's model-management button (official models fetched on demand, plus custom IDs)
- **Website**: name and URL
- **Bank Card**: card details
- **WiFi**: network credentials
- **ID**: identity document details
- **Custom**: unlimited flexible key-value fields

Every sensitive field row has a one-click copy button, and the entry dialog can generate random passwords, UUIDs, and tokens on the spot. Email, account, website, and WiFi entries also accept a **TOTP secret** (paste an `otpauth://` URI or a Base32 key): the card then shows the live 6-digit code, the remaining seconds, a countdown bar, and one-click copy, so two-factor codes are available without reaching for a phone.

<p align="center">
  <img src="images/English-MemoPage-v14.png" alt="Memo manager" width="720" />
</p>

### API Key Management and Detection

Every API Key entry includes a **three-tier detection** system, and all of it runs only against the endpoint you configured. Your key never leaves your machine except to that endpoint.

| Tier | What it does | Token cost |
|------|--------------|-----------|
| **Connectivity test** | Probes `GET /v1/models` to verify the key is valid | 0 |
| **Status diagnosis** | Infers whether balance is present, reads metadata, measures latency and TTFT | 1–3 |
| **Relay probe** | 8 weighted probes detect model substitution, watered-down service, and poisoning | tens to hundreds |

The relay probe is Novara's answer to the API-relay era. It sends randomized, nonce-tagged test prompts and cross-checks eight dimensions: **identity**, **capability benchmarks**, **format compliance**, **token billing**, **tool calling**, **hidden injection**, **response poisoning**, and **long-context truncation**. The result is a weighted risk verdict (trusted, mostly trusted, suspected risk, high risk). Probe data lives in a local, updatable `ProbeDataSet.json`, and every result carries a fixed disclaimer: this is a probabilistic self-check, not legal proof.

<p align="center">
  <img src="images/English-API-v13.png" alt="API connectivity test and relay probe" width="720" />
</p>

## Program and Script Launcher

Programs that would otherwise sit on your desktop, such as BAT, CMD, PS1, and EXE files, can be started from Novara in one click. Each card keeps a name, the full path, and a single launch button, and it can store a launch configuration: arguments, working directory, and always run as administrator.

- **Pre-launch health check**: a **red border** means the target is missing or inaccessible, while a healthy card shows the theme's brand-blue border. Checks run when an entry is created or edited, on a 30-minute timer, at launch, on a full scan from the empty area, and from a card's context menu
- **Runnable types at a glance**: launchable entries (EXE/MSI/MSIX/APPX/COM/SCR/CPL/MSC/JAR, BAT/CMD/PS1/VBS/VBE/JS/JSE/WSF/WSH/SH/PY/PYW/AHK/AU3, LNK/URL) are marked with a **gold divider**, while ordinary paths keep the neutral gray divider; when a target is missing, the red border and red launch icon already show it is unavailable
- **Everything in the context menu**: run as administrator, run with arguments, open the containing folder, copy the path, configure, edit, pin, star, re-check, delete

The launcher is deliberately separate from memos: memos store data, and this page performs actions.

<p align="center">
  <img src="images/English-FilePage-v14.png" alt="Program and script launcher" width="720" />
</p>

## Task Board

A lightweight board that combines to-dos, sticky notes, and timed reminders in one place.

- **Todo cards**: a main task with optional subtasks and smart linkage, where checking every subtask completes the main task and unchecking any subtask reopens it. State persists across restarts.
- **Sticky notes**: quick, unstructured notes; long content or line breaks show an expand button.
- **System reminders**: right-click an empty area to add a countdown card that rings, pulses, and closes itself, and keeps working even when the main application is closed.

<p align="center">
  <img src="images/English-PlanPage-v13.png" alt="Task board" width="720" />
</p>

<p align="center">
  <img src="images/Plan Reminder-v13.png" alt="Reminder gradient on a plan card" width="720" />
</p>

## Desktop Sticky Notes

Send any note or todo card to the desktop with one click. A small standalone process (**StickNoteHost**) keeps notes visible even after the main application closes.

- **Drag and resize**: unlock a note to move it and resize it from any edge
- **Lock and pin**: fix the position, keep it on top, and survive Win+D
- **Card colors**: a self-contained 24-color palette, with color and size persisted per card and context menus that match the main application
- **Theme and language sync**: notes follow the application's theme and language immediately
- **Edit from the desktop**: right-click a note and Novara opens the matching editor
- **Two-way todo sync**: checking a todo on the desktop writes back to the main application, which remains the single source of truth

<p align="center">
  <img src="images/DesktopCard-v13.png" alt="Desktop sticky note" width="720" />
</p>

## Records

One page with two long-form formats:

- **HTML diary**: a rich-text editor (WebView2 and Tiptap) with bold, italic, underline, colors, images, and links, plus a floating capsule toolbar, drag-to-resize images, autosave, and double HTML sanitization against XSS
- **Markdown document**: a source and preview editor (WebView2 and markdown-it) with live preview, suited to project notes, meeting minutes, and knowledge-base pages
- **Markdown import**: bring existing `.md` files in so both you and an AI assistant can read and edit them

A filter bar (mixed, diary, documents) and per-card format badges keep the list organized. Titles are rendered as plain text and limited to 120 characters.

<p align="center">
  <img src="images/English-RecordPage-v13.png" alt="Records list" width="720" />
</p>

<p align="center">
  <img src="images/HtmlEditor-v13.png" alt="Rich text HTML editor" width="720" />
  <img src="images/Markdown Editor - Split Preview Mode-v13.png" alt="Markdown editor split preview" width="720" />
</p>

## Novara Space and Time Capsules

A separate, password-protected space inside Novara. It is opt-in, local-only, and sealed off from everything else.

- **Its own space, its own password**: open it from the hamburger menu. It has a separate password and its own five-attempt lockout, and with the privacy lock enabled it can be entered directly from the lock screen with the space password
- **Sealing is moving, not copying**: dropping a file or folder moves it into the space, so the original leaves its location and is stored as an encrypted container that cannot be previewed or edited while sealed
- **Taking items back is verified**: taking something out writes it to the location you choose, verifies the whole file, and only then removes the sealed copy; name conflicts never overwrite, and folders come back as folders or as an archive
- **Time capsules**: seal something until a chosen moment between one minute and forty years away. Capsules show whether they are locked or expired, expired ones rise to the top, and expiry is evaluated when you enter the space rather than by background polling; clock rollbacks are detected
- **Isolated from every other outlet**: space content is not searched, not synced, not exposed to MCP, not included in snapshots, and not affected by library resets or corruption rebuilds. To take it elsewhere, export a standalone `.novabundle` protected by the space password

<p align="center">
  <img src="images/English-Private%20Space-v13.png" alt="Novara Space" width="720" />
  <img src="images/English-Time%20Capsule-v13.png" alt="Time capsules" width="720" />
</p>

## MCP Agent Interface

Novara includes a native **MCP server** (Model Context Protocol), so any AI assistant, whether Claude, a coding assistant, or a custom agent, can work with your knowledge base as a first-class client. It ships as a separate **`NovaraMCP.exe`** that speaks stdio JSON-RPC 2.0 and forwards every call to the running Novara application, which remains the single data authority.

**16 tools** cover five data types (`memo`, `todo`, `note`, `diary`, `path`):

- `create_memo` · `create_todo` · `create_note` · `create_diary` · `create_path`
- `update_memo` · `update_todo` · `update_note` · `update_diary` · `update_path`
- `delete_item` · `restore_item` · `list_items` · `read_item` · `search_items`
- `get_auth_status`

Novara Space is deliberately **not exposed** through MCP: sealed items stay entirely outside an agent's reach.

**Security model** (enabled from the MCP card in Settings):

- **Off by default**: you turn it on and then copy a token
- **Token authentication**: fixed-time comparison, passed through `NOVARA_MCP_TOKEN` or `--token`
- **Unlock gate**: the database must be unlocked; a locked or encrypted store refuses every request
- **Per-client approval and permissions**: the first connection from any process requires your explicit approval, and each approved client gets its own read, create, update, and delete matrix across the five data types. New clients are read-only everywhere except memos, because the credential vault is the last thing an agent should touch
- **Deletion master switch**: deleting requires both the client's own permission bit and the global switch
- **Audit log**: every call, whether allowed, redacted, or denied, is written to a local log, so you always know what your AI has accessed
- **Sensitive-field redaction**: password, key, and token fields read back as `****`, are excluded from search, and cannot be exposed by renaming their labels

See [`docs/MCP.md`](docs/MCP.md) for the full tool reference and client configuration.

The private-space container format is public, with frozen vectors and a standalone reference implementation: [`docs/seal-container-format.md`](docs/seal-container-format.md) and [`docs/seal_reference_reader.py`](docs/seal_reference_reader.py).

## Novara Snapshot

Export your entire database (memos, paths, todos, notes, and records, whichever you choose) as **one self-contained encrypted HTML file** that can be read anywhere:

- **Open it anywhere**: double-click the file, or host it on your own NAS, server, or any static hosting; the viewer, the decryption, and the data all live inside that single file
- **End-to-end encryption**: the same `.novaenc` AES-256-GCM container used by encrypted backups (PBKDF2-SHA256, 3,000,000 iterations); every export asks for a password and produces the same kind of container, whether or not your local database is encrypted
- **The password is the only key**: it is never stored, never sent, and cannot be recovered; to anyone holding the file, a locked snapshot is just noise
- **Read-only by design**: fields are masked by default with tap-to-reveal, one-click copy, and TOTP codes computed locally in the browser; nothing can be edited, nothing is uploaded, and nothing persists, so a refresh clears the plaintext from memory
- **Honest as-of date**: the viewer states exactly when the snapshot was taken, and updating the data means exporting again
- **Space stays behind**: Novara Space content never enters a snapshot; export it separately as a `.novabundle`

Host it yourself, or send it to someone you trust. The file and the password travel separately.

<p align="center">
  <img src="images/Snapshot-PC-v13.png" alt="Snapshot viewer on desktop" width="720" />
</p>

## Cross-Device Sync

Sync keeps one encrypted state converging across your devices, and it is designed so the server can never read it.

- **Your server, your rules**: run `NovaraSync` on your own PC, NAS, or VPS; it stores versioned ciphertext with a space, device, and version index, and holds no keys, no user accounts, and no telemetry
- **Pairing**: the server prints a space id and an enrollment secret exactly once; you enter them plus the server URL on each device. The space key is generated on the first device and never reaches the server
- **The PC stays authoritative**: the local database is always the source of truth, and if the server is wiped, one push from your PC restores it
- **HTTPS is a built-in requirement**: the browser side needs a secure context, so the deployment guide recommends a TLS-terminating reverse proxy (Caddy, with automatic certificates) or a private network link
- **Conflicts are reported honestly**: when two devices change the same version, the later write wins and the earlier version is kept as a conflict copy, so nothing disappears silently
- **Devices and history**: the device center lists paired devices with their trust state and last sync, and can revoke a device or reset its token; every sync event is written to a local audit log
- **Offline never degrades**: sync is an enhancement, not a dependency
- **Space stays local**: Novara Space is never synced; it is local-only storage with its own password

## Workspaces

Sometimes one flat list is not enough, but folders are too heavy. A **workspace** is a virtual filter that spans memos, paths, todos, notes, and records at once: create one for a project, assign cards to it, and switching workspaces reshapes every list. Cards never move between folders and the database stays flat, so a card can join your workflow without being locked into it.

## Global Search

Press **Ctrl+K** anywhere to search memos, paths, todos, notes, and records in one aggregated list. Search is **indexed** for speed and supports **fuzzy matching** (subsequence matching, so "memo" also finds "memorandum"), with title matches ranked first. Clicking a result jumps straight to the item, switching pages, scrolling it into view, and marking it with a brand-colored pulse.

Ctrl+K is also the **command palette**: type `>` and the same box switches to command mode for creating a memo, todo, note, or diary, opening settings, or locking immediately.

<p align="center">
  <img src="images/Search%20Page-v13.png" alt="Global search" width="720" />
</p>

## Theme System

Light, Dark, and Follow System themes share one brand-button system (primary blue, ghost outline, destructive red) that stays consistent across every dialog. Four paper themes (Cream, Almond, Kraft, and Newsprint) recolor the entire application, including editors and desktop sticky notes, and new installs start on Almond. Brand accents follow the theme as well: Dark and Light keep the classic brand blue, while each paper theme uses its own softened color.

<p align="center">
  <img src="images/Light%20Mode-v13.png" alt="Light theme" width="420" />
  <img src="images/Dark%20Mode-v13.png" alt="Dark theme" width="420" />
  <img src="images/Paper・Cream-v13.png" alt="Paper theme - Cream" width="420" />
  <img src="images/Paper・Almond-v13.png" alt="Paper theme - Almond" width="420" />
  <img src="images/Paper・Kraft-v13.png" alt="Paper theme - Kraft" width="420" />
  <img src="images/Paper・Newsprint-v13.png" alt="Paper theme - Newsprint" width="420" />
</p>

## Five-Language Interface

Novara ships with **five complete interface languages** (简体中文, 繁體中文, English, 한국어, and 日本語) plus a Follow System option. Switching languages restarts the application fully translated, and your data stays language-independent.

## Settings, Tools, and Data Overview

- **Settings**: every switch in one place, including themes (dark, light, paper), the animation toggle, autostart, the privacy lock with Windows Hello and automatic locking, MCP permissions, and the in-app update check
- **Tools**: the data-overview health card, MCP, sync, snapshots, and backup and archive tools
- **Data overview**: encryption status, the latest backup, snapshot count, file integrity, and orphaned references at a glance

<p align="center">
  <img src="images/English-Settings-v13.png" alt="Settings page" width="420" />
  <img src="images/English-Tools-v13.png" alt="Tools page" width="420" />
</p>

## Data Import and Export

Your data stays portable, with no vendor lock-in:

- **Encrypted backup**: export a `.novaenc` authenticated container protected by a separate backup password; when the database is encrypted, plaintext export shows a clear warning
- **Native backup**: plaintext `.novabak` export with a SHA-256 integrity header (older MD5 headers still import); path entries are excluded by default for migration to a new machine
- **CSV import and export**: recognizes Novara, KeePass, Bitwarden, and the Firefox, Chrome, 1Password, and Proton Pass dialects, which makes moving credentials straightforward
- **PDF and HTML collection**: export all records as a printable HTML or PDF collection
- **Markdown export**: per-entry Markdown, with or without images
- **Rolling autosave backups**: up to 10 recoverable local snapshots

## Startup, Tray, and System Integration

- **Start with Windows**: the workspace is ready when you sign in
- **System tray mode**: keep Novara running quietly in the background
- **Quick capture**: press Ctrl+Shift+N anywhere to open a small input box and dispatch the text to a memo, todo, or sticky note
- **Global context menu**: add any file or folder to the launcher from Explorer, or open Novara from the desktop
- **Desktop reminders**: countdown cards keep working after the main application is closed

## Data and Privacy at a Glance

- **Local-first**: everything stays on your machine, with no cloud, no telemetry, and no account
- **Authenticated encryption**: AES-256-GCM with PBKDF2 key derivation (3,000,000 iterations)
- **Servers see only ciphertext**: anything that leaves your machine is encrypted first, and a server only stores or relays ciphertext
- **Sync that you host**: cross-device sync runs on your own server, which holds no keys and can be rebuilt from your PC at any time
- **Portable single file**: `data.novadb` holds every data partition, and an optional password protects the whole database
- **Health checks**: encryption status, the latest backup, snapshot count, file integrity, and orphaned references at a glance
- **A sealed space**: optional Novara Space with its own password, local-only, and excluded from sync, snapshots, MCP, and the recycle bin
- **Agent-ready without leaks**: the MCP interface never sends your data anywhere on its own

## Beyond Windows

Cross-platform development is on the roadmap: ports to iOS, macOS, Linux, and Android are in development and expected to be completed within a few months. No release dates are promised until the builds pass the same verification bar as the Windows release. To be notified when a cross-platform build ships, email **novaraxin@163.com** with the subject line `[Cross-platform]` and we will add you to the announcement list.

## Privacy and Security

- **Privacy Policy**: [English](PRIVACY.md) · [简体中文](PRIVACY.zh-CN.md)
- **Security Policy**: [English](SECURITY.md) · [简体中文](SECURITY.zh-CN.md)

## Code signing policy

Novara does **not** provide Authenticode code signing. The Windows installer is built by CI from the tagged source; verify it with the SHA-256 and Sigstore instructions in [docs/VERIFYING.md](docs/VERIFYING.md). Because it carries no Authenticode signature, Windows may show a SmartScreen warning on first run. Full policy: [docs/CODE_SIGNING_POLICY.md](docs/CODE_SIGNING_POLICY.md).

## License

Novara is released under the [MIT License](LICENSE.md).

---

Novara is free to use and will stay that way. For the latest release and the official guide, visit **novara.xin**.
