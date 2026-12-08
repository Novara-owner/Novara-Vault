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

Novara is a **local-first personal data control layer — for you, and for your AI agents**, built with C# and WinUI 3. Your data lives on your machine in a single encrypted database — **no cloud uploads, no telemetry, no account registration**. Your AI agents can use it through a permission-checked interface, and since 7.0 your data can travel with you: encrypted snapshots you can read anywhere. Since 8.0 it also **synchronizes across your own devices** through a server you host yourself — no account, no official cloud, and the server still only ever handles ciphertext: the plaintext never leaves your control.

Not a password manager. Not a notes app. A data control layer for the AI era — **both you and your AI can use the data, but only you hold the keys.**

Today that layer takes the shape of memos (with built-in API-key connectivity testing), a **program & script launcher** (formerly file path backup), to-dos, sticky notes, and rich-text records, in one fast, native application that works fully offline. Since 13.0 it also includes **Novara Space** — a separate, password-protected place for sealed files and time capsules. Your data lives in `%LocalAppData%\Novara\` as a portable single-file database, optionally protected by **AES-256-GCM authenticated encryption** with a password of up to 64 characters.

> **System requirements (2026):** Windows 10 version 2004 (build 19041) or later, x64. **Windows 10 reached end of support on 14 October 2025**; Novara still installs and runs on it, but no Windows 10 security updates are promised. Use a supported Windows release for a maintained operating system.

---

## Security & Privacy Lock

Optional password protection backed by **AES-256-GCM authenticated encryption**. Once enabled, your entire database is encrypted at rest — every memo, path, todo, note, and record becomes unreadable without the correct password. Passwords may be **6 to 64 characters** and are never stored in plaintext: only a salted, versioned password hash is kept locally (PBKDF2-SHA256, 3,000,000 iterations); the database key itself is derived with **Argon2id** (64 MiB, three passes), while older databases keep opening through PBKDF2 and can upgrade in place. There is no backdoor, no recovery mechanism, and no cloud dependency — if you forget your password, the only way forward is to wipe the database and start over.

GCM adds **authenticated encryption**: any tampering with the encrypted file is detected by the cryptographic tag, so corrupted or modified data is reported instead of silently misread. Older databases upgrade in place: the 2.0-era AES-CBC format migrates to GCM after one confirmation, and since 5.3 the key derivation is calibrated at **3,000,000 PBKDF2 iterations** (format v3) via a one-time opt-in prompt. The current format stores its KDF parameters and salt in a self-describing header, with a SHA-256 integrity checksum for a pre-unlock corruption check.

Security is reinforced by a **30-minute lockout after 5 consecutive failed attempts** — the counter and lock state persist across restarts and use a monotonic clock to resist system-time rollback. Since 5.0, you can also unlock with **Windows Hello** (biometrics / PIN). And since 5.1 the vault can lock itself: on demand (**Ctrl+Shift+L**), after an idle timeout of your choosing, or whenever Windows locks its session. The lock screen follows your system theme, covers the entire window, and clears its input automatically when the window loses focus.

<p align="center">
  <img src="images/English-UnlockPage-v13.png" alt="Privacy lock screen" width="420" />
</p>

## Memo Manager

The home page where all your memos live — the central hub of Novara. Organize entries into custom groups, star or pin important ones for instant access, and move entries between groups via the context menu.

Eight built-in entry types cover the majority of use cases:

- **Email** — address + password
- **Account** — account name + password
- **API Key** — key + endpoint URL; the model list is maintained from the card's model-management button (official models fetched on demand, plus custom IDs)
- **Website** — name + URL
- **Bank Card** — card details
- **WiFi** — network credentials
- **ID** — identity documents
- **Custom** — unlimited flexible key-value fields

Starred and pinned entries are lifted to the top, and every card displays its key information on the second line so you can identify entries at a glance. Sensitive field rows carry a one-click copy button, and a built-in generator creates random passwords, UUIDs, and tokens right inside the entry dialogs.

Email, account, website, and WiFi entries also accept a **TOTP secret** (paste an `otpauth://` URI or a Base32 key): the card then shows a live 6-digit code with remaining seconds, a countdown bar, and one-click copy — a proper two-factor companion without a phone.

<p align="center">
  <img src="images/English-MemoPage-v14.png" alt="Memo manager" width="720" />
</p>

### API Key Management & Detection

Every API Key entry ships with a **three-tier detection** system, run entirely against the endpoint you configured — your key never leaves your machine except to that endpoint:

| Tier | What it does | Token cost |
|------|--------------|-----------|
| **Connectivity test** | Probes `GET /v1/models` to verify the key is valid | 0 |
| **Status diagnosis** | Infers balance presence, reads metadata, measures latency / TTFT | 1–3 |
| **Relay probe** | 8 weighted probes detect model substitution, "watering down", and poisoning | tens–hundreds |

The relay probe is Novara's standout feature for the API-relay era: it sends randomized, nonce-tagged test prompts and cross-checks **identity**, **capability benchmarks**, **format compliance**, **token billing**, **tool calling**, **hidden injection**, **response poisoning**, and **long-context truncation**, then produces a weighted risk verdict (trusted / mostly trusted / suspected risk / high risk). Probe data lives in a local, updatable `ProbeDataSet.json`, and all results carry a fixed disclaimer — this is a probabilistic self-check, not a legal proof.

<p align="center">
  <img src="images/English-API-v13.png" alt="API connectivity test and relay probe" width="720" />
</p>

## Program & Script Launcher

The former path backup page is now a launcher for programs and scripts: keep a BAT, CMD, PS1 or EXE off your desktop and still start it in one click. Each card keeps its name, full path and a single launch button, and can store a launch configuration — arguments, working directory, and always-run-as-administrator.

Path probing now serves as a **pre-launch health check**: a **red border** means the target is missing or inaccessible; a healthy card shows the theme's brand-blue border. Checks run on create/edit, on a 30-minute timer, on startup, on a full scan from the empty area, or via right-click on an individual card.

Cards whose target is a runnable type (EXE/MSI/MSIX/APPX/COM/SCR/CPL/MSC/JAR, BAT/CMD/PS1/VBS/VBE/JS/JSE/WSF/WSH/SH/PY/PYW/AHK/AU3, LNK/URL) mark themselves with a **gold divider line**; ordinary paths keep the neutral divider. A missing runnable target keeps its gold divider — the red border and red launch icon already tell you the target is gone, while the divider answers "is this a launchable entry?".

Right-click any card for **Run as administrator**, **Run with arguments** (hidden when no arguments are saved), open the containing folder, copy the path, **Configure**, **Edit**, pin, star, re-check, or delete. Configure manages saved arguments (used by default, or only from the context menu), the working directory, and always-run-as-administrator; Edit changes name, path and note.

Why not a memo entry type? Memos store data; this page performs actions. Keeping launching on its own page keeps the keyboard and safety semantics of a launcher separate from text records.

<p align="center">
  <img src="images/English-FilePage-v14.png" alt="Program and script launcher" width="720" />
</p>

## Task Dashboard

A lightweight productivity board that combines to-do lists, sticky notes, and timed reminders.

- **Todo cards** — main task + optional subtasks with smart linkage: all subtasks checked auto-completes the main task; unchecking any subtask reopens it. States persist across restarts.
- **Sticky notes** — quick unstructured notes; long content or line breaks show an expand button.
- **System reminders** — right-click the empty board to add a countdown card that rings, pulses, and closes automatically, even when Novara is not running.

<p align="center">
  <img src="images/English-PlanPage-v13.png" alt="Task dashboard" width="720" />
</p>

<p align="center">
  <img src="images/Plan Reminder-v13.png" alt="Reminder gradient on a plan card" width="720" />
</p>

## Desktop Sticky Notes

Send any note or todo card to your desktop with one click. A dedicated lightweight host process (**StickNoteHost**) keeps notes visible even when the main app is closed:

- **Drag & resize** — unlock a note to move it and resize it from any edge
- **Lock & pin** — fix position, stay on top, survive Win+D
- **Color palette** — a self-contained 24-color palette with per-note color and size persistence, and context menus that follow the main app
- **Theme & language sync** — notes follow the app's theme and language instantly
- **Edit on desktop** — right-click a note and Novara opens its editor automatically
- **Bidirectional todo sync** — checking a todo on the desktop writes back to the main app, which stays the single source of truth

<p align="center">
  <img src="images/DesktopCard-v13.png" alt="Desktop sticky note" width="560" />
</p>

## Records

A full-featured long-form platform that hosts two formats in one page:

- **HTML diary** — a rich-text editor (WebView2 + Tiptap) with bold, italic, underline, colors, images, and links; floating capsule toolbar, image drag-resize, auto-save, and double HTML sanitization against XSS
- **Markdown document** — a source / preview split editor (WebView2 + markdown-it) with real-time preview, ideal for project notes, meeting minutes, and knowledge-base pages
- **Import Markdown** — pull in existing `.md` files so both you and an AI agent can read and edit them

A filter bar (mixed / diary / documents) and per-card format badges keep everything organized. Titles are rendered as plain text and limited to 120 characters.

<p align="center">
  <img src="images/English-RecordPage-v13.png" alt="Records list" width="720" />
</p>

<p align="center">
  <img src="images/HtmlEditor-v13.png" alt="Rich text HTML editor" width="420" />
  <img src="images/Markdown Editor - Split Preview Mode-v13.png" alt="Markdown editor split preview" width="420" />
</p>

## Novara Space & Time Capsules

A separate, password-protected place inside Novara — opt-in, local-only, and sealed off from everything else.

- **A separate space, a separate password** — open it from the hamburger menu. It has its own password, its own five-attempt lockout, and can be entered directly from the lock screen with the space password when the privacy lock is on
- **Seal, don't copy** — dropping a file or folder moves it into the space: the original leaves its location (not through the recycle bin) and is stored as an encrypted container that can never be previewed or edited while sealed
- **Take it back, verified** — taking something out writes it to the location you choose, verifies the whole file, and only then removes the sealed copy; name conflicts never overwrite, and folders return as folders or as an archive
- **Time capsules** — seal something until a chosen future moment, from one minute to forty years. Capsules show “locked” or “expired”, expired ones rise to the top, and expiry is evaluated on entry rather than by background polling; clock rollbacks are detected
- **Sealed from everything else** — Space content is not searched, not synced, not exposed to MCP, not included in snapshots or the recycle bin, and survives library reset and corruption rebuild. Export it deliberately as a standalone `.novabundle`, protected by the space password

<p align="center">
  <img src="images/English-Private%20Space-v13.png" alt="Novara Space" width="720" />
  <img src="images/English-Time%20Capsule-v13.png" alt="Time capsules" width="720" />
</p>
<p align="center">
  <img src="images/English-Space%20Settings-v13.png" alt="Space settings" width="420" />
  <img src="images/English-Novara%20Space%20Unlock%20Page-v13.png" alt="Novara Space unlock page" width="420" />
</p>

## Novara Snapshot

The first step of the connected era. Export your entire database — memos, paths, todos, notes, records, your choice — as **one self-contained encrypted HTML file**, and read it anywhere:

- **Open anywhere** — double-click the file, or host it on your own NAS / server / any static hosting; the viewer, the decryption, and the data all live inside that one file
- **End-to-end encryption** — the same `.novaenc` AES-256-GCM container as encrypted backups (PBKDF2-SHA256, 3,000,000 iterations); every export requires a password and produces the same encrypted container, whether or not your local vault is encrypted
- **Your password, your only key** — the password is never stored, never sent, and cannot be recovered; a locked snapshot is just noise to anyone holding the file
- **Read-only by design** — masked fields with tap-to-reveal, one-tap copy, and live TOTP codes computed locally in the browser; nothing edits, nothing uploads, nothing persists (refresh and the plaintext is gone from memory)
- **Data-as-of, honestly** — the viewer shows exactly when the snapshot was taken; update by re-exporting
- **Space stays behind** — Novara Space content is never part of a snapshot; export it deliberately as a standalone `.novabundle`

Host it for yourself, or send the file to someone you trust — file and password travel separately.

<p align="center">
  <img src="images/Snapshot-PC-v13.png" alt="Snapshot viewer on desktop" width="720" />
</p>
<p align="center">
  <img src="images/Snapshot-MB-v13.png" alt="Snapshot viewer on mobile" width="300" />
  <img src="images/Snapshot-UnlockPage-PC-v13.png" alt="Snapshot unlock page on desktop" width="420" />
</p>

## Cross-Device Sync

Sync keeps one encrypted state converging across your devices — and it is built so the server can never read it.

- **Your server, your rules** — run `NovaraSync` on your own PC, NAS or VPS; it stores versioned ciphertext with a space / device / version index, and holds no key, no user accounts and no telemetry
- **Pairing** — the server prints a space id and an enrollment secret exactly once; you enter those plus its URL on each device. The space key is generated on the first device and never reaches the server
- **The PC stays the authority** — your local database is always the source of truth; wipe the server and one push from your PC restores it
- **HTTPS by design** — the browser side needs a secure context, so the deployment guide recommends a TLS-terminating reverse proxy (Caddy, with automatic certificates) or a private network link
- **Conflicts, stated honestly** — when two devices change the same version the later write wins, and the earlier version is kept as a conflict copy so nothing disappears silently
- **Devices and history** — the device center lists paired devices with trust state and last sync, revokes a device or resets its token, and every sync event lands in a local audit log
- **Offline never degrades** — sync is an enhancement, not a dependency
- **Space stays local** — Novara Space is never synced; it is a local-only store with its own password

## Workspaces

Sometimes one flat list isn't enough, but folders are overkill. A **workspace** is a virtual filter that spans memos, paths, todos, notes, and records at once: create a space for a project, assign cards to it, and switching spaces reshapes every list. Cards never move between "folders" — the database stays flat — so a card can belong to your workflow without being locked into it.

## Global Search

Press **Ctrl+K** anywhere to search memos, paths, todos, notes, and records in one aggregated list. Search is **indexed** for speed and supports **fuzzy matching** (subsequence matching, e.g. "memo" hits "memorandum"), with title hits ranked first. Click a result to jump straight to the item — Novara navigates, scrolls the target into view, and pulses it with a brand-colored flash.

Ctrl+K doubles as a **command palette**: type `>` and the same box runs commands — create a memo / todo / note / diary, open the recycle bin or settings, lock the vault now.

<p align="center">
  <img src="images/Search%20Page-v13.png" alt="Global search" width="720" />
  <img src="images/English-Search%20Page-Command%20Tools-v13.png" alt="Command palette tools" width="720" />
</p>

## Recycle Bin

Deleted cards are never lost instantly — they move to a **Recycle Bin** with a **7-day auto-purge**, recoverable for a week before permanent removal on the next startup. Supports restore, permanent delete (red double-confirmation), clear all, and a mixed chronological list. Recycled data is excluded from exports.

<p align="center">
  <img src="images/RecycleBin-v13.png" alt="Recycle bin" width="720" />
</p>

## MCP Agent Interface

Novara exposes a native **MCP server** (Model Context Protocol) so any AI agent — Claude, coding assistants, or custom agents — can work with your knowledge base as a first-class client. It ships as a separate **`NovaraMCP.exe`** that speaks stdio JSON-RPC 2.0 and forwards every call to the running Novara app (the single data authority).

**16 tools** across five data types (`memo` / `todo` / `note` / `diary` / `path`):

- `create_memo` · `create_todo` · `create_note` · `create_diary` · `create_path`
- `update_memo` · `update_todo` · `update_note` · `update_diary` · `update_path`
- `delete_item` · `restore_item` · `list_items` · `read_item` · `search_items`
- `get_auth_status`

Novara Space is deliberately **not exposed** through MCP: sealed items are outside the agent surface entirely.

**Security model** (enabled in Settings → MCP card):

- **Off by default** — you opt in, then copy a token
- **Token auth** — fixed-time comparison; passed via `NOVARA_MCP_TOKEN` or `--token`
- **Unlock gate** — the database must be unlocked; a locked/encrypted store refuses every request
- **Per-client approval & permissions** — the first connection from any process requires your explicit approval, and each approved client gets its own read / create / update / delete matrix across the five data types. New clients start read-only everywhere except memos — the credential vault is the last thing an agent should touch, so it is the first thing that's held back
- **Deletion master switch** — deleting requires both the client's own permission bit and a global toggle
- **Audit log** — every call (allowed, redacted, or denied) is recorded locally. You always know what your AI has accessed
- **Sensitive-field redaction** — password/key/token fields read back as `****`, are excluded from search, and cannot be smuggled out by renaming their labels

See [`docs/MCP.md`](docs/MCP.md) for the full tool reference and client configuration.

The private-space container format is public, with frozen vectors and a standalone reader: [`docs/seal-container-format.md`](docs/seal-container-format.md) and [`docs/seal_reference_reader.py`](docs/seal_reference_reader.py).

## Five-Language UI

Novara ships with **five complete interface languages** — 简体中文, 繁體中文, English, 한국어, and 日本語 — plus a **Follow System** option. Switching restarts the app fully translated; your data stays language-independent.

## Theme System

Light, Dark, and Follow System themes with a unified brand-button system (primary blue / ghost outline / destructive red) consistent across every dialog. Since 9.0, four paper palettes — Cream, Almond, Kraft, and Newsprint — recolor the entire app, editors and desktop sticky notes included, and new installs start on Almond. Brand accents adapt to the theme as well: dark and light keep the classic brand blue, while each paper theme carries its own softened palette color.

<p align="center">
  <img src="images/Light%20Mode-v13.png" alt="Light theme" width="420" />
  <img src="images/Dark%20Mode-v13.png" alt="Dark theme" width="420" />
</p>
<p align="center">
  <img src="images/Paper・Cream-v13.png" alt="Paper theme - Cream" width="420" />
  <img src="images/Paper・Almond-v13.png" alt="Paper theme - Almond" width="420" />
</p>
<p align="center">
  <img src="images/Paper・Kraft-v13.png" alt="Paper theme - Kraft" width="420" />
  <img src="images/Paper・Newsprint-v13.png" alt="Paper theme - Newsprint" width="420" />
</p>

## Settings, Tools & Data Overview

- **Settings** — every switch in one place: themes (dark, light, paper), the animation toggle, autostart, the privacy lock with Windows Hello and auto-lock, MCP permissions, and the in-app update checker
- **Tools** — the data-overview health card, MCP, sync, snapshots, backup and archive tools
- **Data overview** — encryption status, latest backup, snapshot count, file integrity, and orphan references at a glance

<p align="center">
  <img src="images/English-Settings-v13.png" alt="Settings page" width="420" />
  <img src="images/English-Tools-v13.png" alt="Tools page" width="420" />
</p>

## Data Import & Export

Your data moves with you, freely and without vendor lock-in:

- **Encrypted backups** — export an authenticated `.novaenc` container protected by a separate backup password; plaintext exports warn when your vault is encrypted
- **Native backup** — plaintext `.novabak` export with a SHA-256 integrity header (older MD5-headered files still import); path entries excluded by default for new-machine migration
- **CSV import/export** — auto-detects Novara, KeePass, Bitwarden, and the Firefox / Chrome / 1Password / Proton Pass dialects for migrating credentials
- **PDF / HTML collection** — export all records as a printable HTML or PDF collection
- **Markdown export** — per-entry Markdown, with or without images
- **Rolling auto-backup** — up to 10 local snapshots you can restore from

## Beyond Windows

Cross-platform development is on the roadmap: ports to iOS, macOS, Linux and Android are planned and under development, expected to be completed within a few months. No release dates are promised until the builds pass the same verification bar as the Windows release. If you want to be notified when a cross-platform build ships, email **owner@novara.xin** with the subject line `[Cross-platform]` and we will add you to the announcement list.

## Startup, Tray & System Integration

- **Auto-start with Windows** — your workspace is ready when you log in
- **System tray mode** — keep Novara running silently in the background
- **Quick Capture** — Ctrl+Shift+N from anywhere: a small overlay takes the text and dispatches it to a memo, todo, or note
- **Global right-click menu** — add any folder/file to path backups from Explorer, or open Novara from the desktop
- **Desktop reminders** — countdown cards keep working even when the app is closed

## Data & Privacy at a Glance

- **Local-first**: everything stays on your machine — no cloud, no telemetry, no account
- **Authenticated encryption**: AES-256-GCM with PBKDF2 key derivation (3,000,000 iterations since format v3)
- **Ciphertext-only servers**: in the connected era, anything that leaves your machine is encrypted first — a server only ever stores or relays ciphertext
- **Sync you host**: cross-device sync runs through your own server, which holds no keys and can be rebuilt from your PC at any time
- **Portable single file**: `data.novadb` holds all seven partitions; optional password protects the whole database
- **Health check**: encryption status, latest backup, snapshot count, file integrity, and orphan references at a glance
- **Recoverable deletes**: the recycle bin gives you a week before anything is truly gone
- **A sealed space**: optional Novara Space with its own password — local-only, excluded from sync, snapshots, MCP and the recycle bin
- **Agent-ready without data leaks**: the MCP interface never sends your data anywhere by itself

## Privacy & Security

- **Privacy Policy** — [English](PRIVACY.md) · [简体中文](PRIVACY.zh-CN.md)
- **Security Policy** — [English](SECURITY.md) · [简体中文](SECURITY.zh-CN.md)

## Code signing policy

Novara does **not** provide Authenticode code signing. The Windows installer is built by CI from the tagged source; verify it with the SHA-256 and Sigstore instructions in [docs/VERIFYING.md](docs/VERIFYING.md). Because it carries no Authenticode signature, Windows may show a SmartScreen warning on first run. Full policy: [docs/CODE_SIGNING_POLICY.md](docs/CODE_SIGNING_POLICY.md).

## License

Novara is released under the [MIT License](LICENSE.md).

---

Novara is free to use and designed to stay that way. For the latest releases and the official guide, visit **novara.xin**.
