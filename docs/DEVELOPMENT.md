# Novara Development Manual

<p align="center"><strong>English</strong> · <a href="DEVELOPMENT.zh-CN.md">简体中文</a></p>

> This document is aimed at developers and power users, providing a complete introduction to Novara's architecture design, core mechanisms, and the concrete implementation of every page.
> Official site: <https://novara.xin> · Repository: Novara-owner/Novara-Vault

---

## Table of Contents

1. [Project Overview](#1-project-overview)
2. [Tech Stack](#2-tech-stack)
3. [Solution Structure](#3-solution-structure)
4. [Storage & Data Model](#4-storage--data-model)
5. [Security & Encryption](#5-security--encryption)
6. [Privacy Lock & Lock Screen](#6-privacy-lock--lock-screen)
7. [Welcome Page](#7-welcome-page)
8. [Memo Page (BasicMemoPage)](#8-memo-page-basicmemopage)
9. [Program and Script Launcher Page (FilePathPage)](#9-program-and-script-launcher-page-filepathpage)
10. [Plan Page (PlanPage)](#10-plan-page-planpage)
11. [Records Page & Editor (DiaryPage / DiaryEditorPage)](#11-records-page--editor-diarypage--diaryeditorpage)
12. [Settings & Tools Pages (SettingsPage / ToolsPage)](#12-settings--tools-pages-settingspage--toolspage)
13. [Global Search (SearchPage)](#13-global-search-searchpage)
14. [Recycle Bin (TrashPage)](#14-recycle-bin-trashpage)
15. [Desktop Sticky Notes (StickNoteHost)](#15-desktop-sticky-notes-sticknotehost)
16. [MCP Agent Interface](#16-mcp-agent-interface)
17. [Connectivity Era (Snapshot, Sync, Self-Hosting)](#17-connectivity-era-snapshot-sync-self-hosting)
18. [Theme & Internationalization](#18-theme--internationalization)
19. [Reminder System](#19-reminder-system)
20. [Import & Export](#20-import--export)
21. [API Three-Tier Detection](#21-api-three-tier-detection)
22. [Window, Tray & Single Instance](#22-window-tray--single-instance)
23. [Core Services in Depth](#23-core-services-in-depth)
24. [Build & Release](#24-build--release)
25. [Testing](#25-testing)
26. [Directory Structure](#26-directory-structure)
27. [Version History](#27-version-history)
28. [Coding Style](#28-coding-style)

---

## 1. Project Overview

Novara is a **local-first, four-in-one personal knowledge manager** (a Windows desktop application built on WinUI 3).

Four tabs + a settings page + an optional privacy lock:

| Tab | Function |
|--------|------|
| **Memo** | Manages account / password / API Key / email / website / bank card / WiFi / ID / custom entries in groups; per-field copy buttons, TOTP two-factor, star & pin, API connectivity detection |
| **Program & script launcher** | Registers program / script / file / folder paths; single launch button (arguments / working directory / always-admin configurable), gold divider on runnable cards, existence detection (brand-blue / red) |
| **Plan** | Todo + note cards (star / pin / sort / expand); "Send to desktop" standalone sticky note; timed reminders |
| **Records** | Rich-text diary (HTML) + Markdown document dual-format editor, timeline review, filtering |

Core design principles:

- **Local-first**: all data is stored in a local single file (`%LocalAppData%\Novara\data.novadb`), no cloud sync, no telemetry.
- **Optional encryption**: AES-256-GCM with Argon2id (v5) or PBKDF2 (older formats); the whole database is encrypted when the privacy lock is on.
- **Privacy lock**: optional; lock-screen password + a 30-minute lockout after 5 consecutive failures; supports Windows Hello unlock.
- **Five languages**: Simplified Chinese / Traditional Chinese / English / 한국어 / 日本語.
- **Theme**: light / dark / follow system + Paper tier (four paper color schemes).
- **Desktop sticky note**: a standalone `StickNoteHost` process, linked with the main app's "Send to desktop".
- **MCP interface**: exposes a local MCP service with 16 tools for AI agents to read and write data.
- **Single-file distribution**: .NET self-contained + Inno Setup installer.

---

## 2. Tech Stack

| Layer | Technology |
|----|------|
| UI framework | WinUI 3 (Microsoft.WindowsAppSDK 2.5.1) |
| Runtime | .NET 10 (`net10.0-windows10.0.26100.0`, Windows 10 2004 minimum; Windows 10 is past end of support) |
| Language | C# |
| Rich-text editor | WebView2 (Tiptap rich text + markdown-it Markdown) |
| Tray | H.NotifyIcon.WinUI |
| Storage | single-file JSON (`NovaraStore`), optional AES-GCM encryption |
| Desktop sticky note | standalone `StickNoteHost` process (FileSystemWatcher sync) |
| MCP | `NovaraMCP.exe` (stdio front end) + named pipe |
| Sync server | ASP.NET Core 10 minimal API (`Novara.Server`, single-file self-contained; SQLite + filesystem blobs) |
| HTML parsing / sanitization | AngleSharp |
| Testing | xUnit (`Novara.Tests`, referencing the pure-logic library `Novara.Core`) |
| Build | MSBuild / `dotnet publish` self-contained; Inno Setup installer |

---

## 3. Solution Structure

The `Novara.slnx` solution contains seven projects:

```
Novara/
├── Novara.csproj        main program (WinUI 3 UI layer)
├── Novara.Core/         pure-logic library (net10.0, no WinUI, referenceable by xUnit)
├── Novara.Tests/        xUnit unit tests
├── StickNoteHost/       desktop sticky note standalone process (no main window, tray-resident)
├── NovaraMCP/           MCP stdio front end (pure net10.0 console, single-file publish)
├── Novara.Server/       self-hosted sync server host (ASP.NET Core 10, single-file publish)
└── Novara.Sync.Server/  sync server library (space storage, token auth, retention policy)
```

**Layering principle**:

- `Novara.Core` is the "pure logic" layer: Models / CryptoService / ApiProbeService / ApiChatClient / ApiDiagnoseService / RelayProbeService / ProbeDataSetLoader / PasswordService / NovaraStore / McpLogic / CsvImportExportService / Loc / CoreEnv, plus the sealed-store subsystem (`SealService`, `SealIndex`/`SealJournal`, `SealContainer*`/`SealBundle*`). It has no WinUI dependency and can be unit-tested independently.
- The main project's `Services/` is the "UI-related services": StartupService / StickySync / ContextMenuService / CrashLogger / AutoBackupService / McpService / WindowsHelloService / ToastService / ReminderScheduler / ChunkedRender / HtmlSanitizer / DialogDepth / Motion / GlobalHotkeyService / NetworkActivityService / CountdownBorder / RelayCommand, etc.
- `Novara.Sync.Server` is the sync server's logic: `TokenAuth` (token hashing, constant-time comparison, failure rate limiting), `SqliteSpaceStore` / `FileSpaceStore` (versioned ciphertext storage) and `RetentionPolicy`. `Novara.Server` is its thin ASP.NET Core host plus the `space` CLI. Both target `net10.0` and have no WinUI dependency; the desktop side and `Novara.Core` also target `net10.0`.
- `Pages/` contains eleven pages: BasicMemoPage / FilePathPage / PlanPage / DiaryPage / DiaryEditorPage / SettingsPage / LockScreenPage / SearchPage / TrashPage / ToolsPage / SealPage.

**Core decoupling**:

- **i18n injection**: `Novara.Core` injects the main program's `App.GetString` through `Loc.T`; the logic library never depends directly on UI resources.
- **Data directory injection**: `CoreEnv.DataDirName` provides the data directory name (`Novara-Dev` for Debug, `Novara` for Release), isolating the development / release environments.

---

## 4. Storage & Data Model

### 4.1 Unified single file

All user data lives in `%LocalAppData%\Novara\data.novadb`, internally a fixed JSON structure with seven isolated partitions:

| Partition | Content | Corresponding model |
|------|------|---------|
| `DiaryItems` | Diary / Markdown documents | `DiaryEntry` |
| `PathBackupItems` | File path backup entries | `FilePathEntry` |
| `TodoCards` | Todo cards | `TodoCard` |
| `NoteCards` | Note cards | `NoteCard` |
| `MemoGroups` | Memo groups | `MemoGroup` |
| `MemoEntries` | Memo entries | `MemoEntry` |
| `AppSettings` | App settings | `AppSettings` |

**Hard constraint: cross-partition queries are forbidden**: each page reads and writes only its own partition.

### 4.2 File header format

The file header is a fixed 22 bytes:

```
[4B "NOVA"] [1B version] [1B encryption flag] [16B MD5]
```

- Plaintext body = JSON; encrypted = GZip + AES.
- After writing, sets the `Hidden | ReadOnly` attributes, protected by an exclusive lock.

### 4.3 Read/write mechanism

- **Startup**: loads the whole database into memory at once (`App.Store` static singleton).
- **Flush to disk**: every add/delete/edit triggers an immediate background asynchronous full flush — `SemaphoreSlim` serialization + latest-snapshot merge + 300ms debounce + `Task.Run`; writes use `tmp + Move` atomic replacement + `Flush(true)`.
- **Exit**: forced synchronous fallback (`SaveSync`).
- **Safety valve**: `Save` is forbidden in the encrypted / corrupted state (to prevent overwriting).
- **Startup detection**: file missing → silently create a blank database; corrupted → delete the three files and rebuild after a confirmation dialog.

### 4.4 Data model in detail

**MemoGroup (memo group)**: `Id` / `Name` / `IconKey` / `CreatedAt` / `IsStarred` / `IsPinned`. Groups are physically deleted (never soft-deleted); their entries are rescued as standalone entries first.

**MemoEntry (memo entry)**: `Id` / `GroupId` (foreign key, null = ungrouped) / `Name` / `Type` / `KeyInfo` / `Fields` (list of `EntryField`) / `IconKey` / `CreatedAt` / `IsStarred` / `IsPinned` / `IsDeleted` / `DeletedAt` / `WorkspaceId` / `Protocol` (API detection success status).

**EntryField (entry field)**: `Label` / `Value` / `CanCopy` (whether one-click copy is allowed; true for sensitive fields).

**FilePathEntry (file path entry)**: `Id` / `Name` / `Path` / `Note` / `CreatedAt` / `IsStarred` / `IsPinned` / `IsDeleted` / `DeletedAt` / `WorkspaceId`, plus the launch fields `LaunchArguments` / `WorkingDirectory` / `AlwaysUseArguments` / `AlwaysAdmin` (older records read them as defaults). (The path page keeps UI-list order; there is no separate `Order` field.)

**TodoCard (todo)**: `Id` / `Title` / `IconKey` / `MainText` / `SubTexts` / `CheckedStates` / `CreatedAt` / `IsStarred` / `IsPinned` / `IsDeleted` / `DeletedAt` / `Order` / `ReminderAt` / `ReminderSetAt` / `WorkspaceId`.

**NoteCard (note)**: `Id` / `Title` / `IconKey` / `Content` / `CreatedAt` / `IsStarred` / `IsPinned` / `IsDeleted` / `DeletedAt` / `Order` / `ReminderAt` / `ReminderSetAt` / `WorkspaceId`.

**DiaryEntry (diary / document)**: `Id` / `Title` / `Content` / `CreatedAt` / `ModifiedAt` / `IsPinned` / `PinnedAt` / `IsStarred` / `IsDeleted` / `DeletedAt` / `Order` / `Format` ("html" = rich-text diary default / "markdown" = MD document, zero migration) / `WorkspaceId`.

**AppSettings (settings)**: theme / language / auto-start / context menu / close behavior / visible tabs / privacy lock / auto-lock / welcome page & tour / backup / MCP (master switch, per-client permission matrices, audit settings) / workspaces, etc.

### 4.5 Data conventions

- **Memo partition**: flat list + foreign-key relation (`MemoGroup.Id` / `MemoEntry.GroupId`, null = ungrouped), nesting forbidden. When a group is deleted, its entries have `GroupId` set to null (rescued as standalone entries).
- **Stored values are language-independent**: internal enum / status values (Type, Theme, CloseBehavior, VisibleTabs) **are persisted as Chinese literals**, with display text translated by the UI layer. Future versions must not write language-dependent literals to storage.
- **Soft delete**: all five entity types (memo entry / file path / todo / note / diary) carry `IsDeleted / DeletedAt` for soft delete, moving to the recycle bin.
- **Sorting**: todo / note / diary use the `Order` field (0 = not manually sorted, time descending; >0 = user drag-defined order).
- **Workspaces**: each of the five entity types carries a `WorkspaceId` (empty = unassigned). Workspaces themselves live in `AppSettings` as a flat list of names — a virtual filter layer, not a storage hierarchy.
- **New card placement**: newly created cards are always inserted at the front of the "non-pinned area" (after pinned cards, before regular cards).

---

## 5. Security & Encryption

### 5.1 Encryption algorithm

- **Encryption**: AES-256-GCM (v2 header structure; parameters are implied by the version byte). 12-byte nonce + 16-byte tag; authentication relies on the GCM tag, the MD5 field is zeroed and not verified.
- **Key derivation**: **Argon2id** (m=64 MiB, t=3, p=1; the parameters live in the header, so tuning does not need a new version byte). Older formats use PBKDF2-SHA256 — **3,000,000 iterations** (≈340 ms unlock on the reference machine). Databases on an older format are offered a one-time upgrade to v5 after unlock; refusal is remembered and the manual entry stays in Settings.
- **Legacy compatibility**: legacy AES-CBC data (v1) is automatically migrated to v2 GCM after unlock.

### 5.2 Version matrix

| Version | Meaning |
|------|------|
| v1 plaintext | always v1 (2.0 compatible), no encryption |
| v1 CBC | 2.0 legacy encryption; a one-time migration confirmation pops up after unlock → upgrade to v2 |
| v2 GCM | GCM with 100,000-iteration PBKDF2 (legacy format) |
| v3 GCM | GCM with 3,000,000-iteration PBKDF2 |
| v5 | Self-describing 63-byte header: Argon2id (m=64 MiB, t=3, p=1) or PBKDF2, SHA-256 integrity precheck, AAD over the header — the current scheme; **not readable by older releases that predate v5** |

### 5.3 Password hash stored separately

The password hash is stored in a separate plaintext small file `security.dat` (dual salt: hash salt + derivation salt), **not encrypted along with the database**: because there is no readable key during the lock-screen phase. The hash format is versioned: V1 = salted SHA-256 (legacy files keep working), V2 = PBKDF2-SHA256 with 3,000,000 iterations (new files; legacy files upgrade silently after the first successful verification).

### 5.4 Password-change transaction

Password change is a **transaction**: first re-encrypt `data.novadb` (`Reencrypt`) then swap `security.dat`; if either step fails, the passwords of the two files stay consistent. Forgetting the password = wipe all data and rebuild an empty database, no backdoor.

---

## 6. Privacy Lock & Lock Screen

### 6.1 Startup verification flow

```
Read encryption flag
  ├─ plaintext → load directly → enter main UI
  └─ encrypted → read security.dat → show lock screen (follows system theme)
           → verify password → derive key, decrypt & load → read AppSettings for global refresh → enter main UI
```

### 6.2 Lock screen (LockScreenPage) implementation

**Layout** (vertically centered StackPanel):

- "Privacy Lock" title (theme color, follows the theme).
- Password input (a single PasswordBox, long password, custom template that vertically centers the text + Reveal eye + placeholder).
- "Unlock with Windows Hello" text (shown only when Hello is enabled, brand color, clickable, breathing animation).
- Unlock button (circular brand-blue button with an arrow icon).
- "Forgot password" text (at the very bottom of the page, 30px from the bottom).

**Core logic**:

- **Password submit**: Enter / unlock button → `VerifyAsync` → `LoadWithPassword`.
- **Submit**: the password is submitted with Enter or the unlock button, full stop. Typing alone never triggers an unlock attempt; every explicit submit counts, and the 30-minute lockout budget is enforced uniformly.
- **Error feedback**: wrong → red flash + shake (`ShakeAndFlashAsync`); on success the content flies out (`PlayExitAnimation`: title moves left -240, input box moves right +240, Windows Hello text moves left, "forgot password" moves down).
- **5-attempt lockout**: 5 consecutive failures → red countdown breathing (30 minutes, persisted in `lockout.dat`, restored across restarts).
- **Clear password on window blur** (anti-shoulder-surfing, rule G13).
- **Windows Hello unlock**: click "Unlock with Windows Hello" → `RequestVerificationAsync` pops the native Hello → `PasswordVault` reads the password back → `LoadWithPassword` reuses the unlock path. On failure, reuse `ShakeAndFlashAsync`. When enabled, auto-attempts once (1s delay, waiting for the entrance animation).
- **Forgot password**: confirmation dialog → clear the three files → rebuild a blank plaintext database.

---

## 7. Welcome Page

The welcome page is a full-screen overlay shown on first launch (or when "show welcome page" is enabled).

**Layout**:

- Logo (brand image, centered).
- "Novara" title (two layers: shadow text + main text, Century Gothic 80px).
- Subtitle (brand tagline, wide letter spacing).
- "Click anywhere to start" hint (breathing animation).

**Animation**:

- Entrance animation: logo fades in, title slides in from the left, subtitle slides in from the right, hint fades in (staggered BeginTime).
- Hint breathing: Opacity 0.3↔0.7 loop.
- Fade-out animation: on click, the **ink-drop melt** takes over (the main path when animations are enabled, see 7.1); when animations are off or the melt fails, it falls back to a linear 400ms overlay fade. Then the breathing animation stops → enters the main content → the navigation bar fades in.

**Responsive**: `UpdateWelcomeLayout` scales each element's size according to the window height + uses Transform for positioning (`WelcomeLogoTransform.Y = -0.2875 * h`, etc.).

**Display logic**:

- `WelcomeOnLaunch = true`: show on every double-click launch.
- `WelcomeOnLaunch = false` + `HasCompletedWelcome = true`: skip the welcome page and go straight to the main content.
- Clicking the welcome page writes `HasCompletedWelcome = true` and flushes to disk synchronously.

### 7.1 Welcome exit — sand shatter (melt and plain fade as fallbacks)

Clicking anywhere on the welcome page shatters the brand mark into **100,072 real-colour grains** (each grain is a sampled logo pixel; sampling is 389×389 over the 1024² source, alpha ≥ 120). Burst takes the logo's live rectangle and the click point, gives every grain a radial outward velocity (300–940 DIP/s plus a click-direction bias), applies light gravity (210) and drag (1.25/s), and fades the tail over the last 0.7 s of a 1.4 s life. The engine warms during the welcome page (pixels, surface and a first render), culls grains once they leave the window by 160 DIP, and reports frame pacing to `perf.log`. The 620 ms swap shows the main content underneath; the carousel appears only after the sand finishes, via a low-priority dispatcher callback. If the sand engine is unavailable, the melt path (`PaintMeltBlob` / `SpreadBlob`) is the fallback; with animations off, a linear 400 ms fade is the final fallback.

### 7.2 First-launch guide (full-screen eight pages + ink-drop finale, including the Novara Space page)

- **Trigger**: shown full-screen on first launch while `HasCompletedCarousel = false`; finishing or "skip" sets the flag and it never shows again.
- **Eight pages**: entry (everything starts in the right-click menu) → the four tabs (memo / paths / plan / records introductions) → quick invocation (edge handle + the search / capture / lock hotkeys) → privacy lock & Windows Hello → **Novara Space** (seal, time capsules, and what stays outside) → the MCP interface → interconnect (snapshot & sync) → finale ("Get started"). "Skip" jumps to the last page, not out of the guide.
- **Page transition**: horizontal slide-out / slide-in (300 ms Accelerate; the old page fades out over 210 ms, the new page fades in over 200 ms after a 30 ms delay).
- **Ink-drop finale**: clicking "Get started" on the last page bursts three ink drops from the button (same parameters as the melt fallback); a `CompositionBackdropBlur` dissolves the guide layer (BlurAmount 6→0) while the main content cross-fades in; on completion `HasCompletedCarousel = true`.
- **Always plays**: the guide finale is **not gated** by the animation toggle; the welcome-page sand is gated by it (fallbacks when off).

---

## 8. Memo Page (BasicMemoPage)

Tab 1, manages memo groups and entries.

### 8.1 Features

- Group management + entry management + search + dialog editing + API connectivity detection.
- Group / entry star & pin corner badges (on the corresponding card only); pinned cards come first.
- Double-click an entry to copy the sensitive field.
- Group deletion: entries in the group are rescued as standalone entries (GroupId=null).
- The ungrouped card is always at the bottom; group cards never appear below it.

### 8.2 Entry types and fields

| Type | Required fields | Other fields |
|------|---------|---------|
| Email | address | password / note |
| Account | account name | password / URL / note |
| API Key | name | Key / URL / note |
| Website | URL | account / password / note |
| Bank Card | card number | cardholder / expiry / CVV / password / note |
| WiFi | network name | password / note |
| ID | ID number | name / issuing authority / validity / note |
| Custom | name | free-form fields |

- Form slots `FormField2~7` (7 rows).
- Edit backfill maps by **field label** (`FieldSlotFor(type, label)`) rather than position, compatible with legacy data.
- A Custom type with no icon explicitly chosen gets a **randomly assigned** Group icon (does not reuse the old puzzle default).
- Sensitive fields `CanCopy = true` (card number / CVV / password / network name / ID number / account / URL, etc.).

### 8.3 Core data structures

- `_groupIds` / `_entryIds`: Border → Guid mapping (stable in-memory keys; GUID for persistence).
- `_starredCards` / `_pinnedGroupCard` / `_pinnedEntryCards` (HashSet): star / pin state. Pinning is region-based: a pinned entry sits at the top of its own region (its group's entry stack, or the ungrouped stack — queried via `RegionPinnedEntryCard(container)`) and never escapes it; the pinned group is globally unique and lifts the whole group to the top of the list.
- `_standaloneEntries` / `_entriesInGroup`: ungrouped entries / entries in group lists.
- `_targetGroupCard` / `_pendingMoveEntry` / `_editingEntryCard`: dialog operation markers (Hide completion + Unloaded double cleanup).

### 8.4 Interaction rules

- Dialog open: click the transparent scrim to close; clicks inside the dialog do not close it.
- API Key card: the second line shows the URL; the card carries a "Detect" button (three-tier connectivity check with history) and a model-management button (official models fetched on demand, one read-only tier and two single-select tiers, stars instead of delete, custom IDs kept as an escape hatch).
- Move in / out: `MenuFlyoutSubItem` second-level submenu (group icon + ungrouped).
- Drag sorting: ghost copy follows the pointer, the real card stays put (stable version, see 10.5).
- New entry placement: after pinned cards, before the ungrouped card (inserted at the front within the group).

---

## 9. Program and Script Launcher Page (FilePathPage)

Tab 2, program & script launcher (formerly path backup): each card shows only its name and a single path line on the left, with one launch button on the right.

### 9.1 Features

- Card: name / single path line (property and note rows are gone); single launch button on the right (circle + triangle, brand blue, danger red when invalid), the whole circle scales to 1.3 on hover; no visual focus ring anywhere (system focus visuals are suppressed on custom-styled controls — keyboard operability is unchanged, only the indicator is gone).
- Runnable marker: no extra icon — cards whose target is a runnable type (EXE/MSI/MSIX/APPX/COM/SCR/CPL/MSC/JAR, BAT/CMD/PS1/VBS/VBE/JS/JSE/WSF/WSH/SH/PY/PYW/AHK/AU3, LNK/URL) use a gold divider line `#FFD700`; ordinary paths keep the neutral divider; folders fall back to neutral; invalid runnable cards keep the gold divider (the red border and red launch icon carry the failure state).
- Launch semantics: the launch button applies "always admin" and "always use arguments"; the context menu offers "Run as administrator" and "Run with arguments" (hidden when no arguments are saved, inherits always-admin); a missing working directory falls back to the file's directory with a notice; `.lnk` keeps the shortcut's own working directory.
- Configure dialog: read-only properties (type / full path / size / file count / created·modified / last check) + launch arguments + "always use these arguments" (grayed out and unchecked while arguments are empty; auto-checked once on first input) + working directory (browse / clear, empty = file directory) + "always run as administrator"; folders hide the three launch blocks.
- Path validity detection: valid = brand color (deep / light theme `#7276FF`, paper themes follow their scheme) / invalid = the theme's danger red `AppDangerTextBrush`; five triggers: create / edit, 30-minute timer, startup, full scan from the empty area, single-card right-click.
- Copy path Toast; open containing folder with `explorer /select`; invalid cards only show a notice instead of launching / opening.
- Pinned card first; drag sorting.

### 9.2 Core implementation

- `FilePathLaunchPlan` / `FilePathLauncher` (Novara.Core): launch decision table and `ProcessStartInfo` construction (admin `runas`, error classification).
- `FilePathRunnable`: extension → runnable boolean (case-insensitive, 25 types).
- `_launchButtons` / `_launchIconShapes` / `_cardDividers`: single launch button, circle + triangle brushes, divider references.
- `_autoCheckTimer`: 30-minute DispatcherTimer full detection.
- `_cardBaseBorderColor`: card base border color (used to restore on hover); card hover: only that card's border changes color + lifts up (independent brush copy).
- Drag sorting: ghost copy (same stable version as the plan page).

---

## 10. Plan Page (PlanPage)

Tab 3, todo + note cards.

### 10.1 Todo cards

**Card structure**: title row (icon + title + pin + star + completion badge + expand button) + body (main todo row + sub-todo rows).

**Check linkage** (the single linkage trigger point: sub-todo check state change):

- All sub-todos checked → main auto-checks + collapses.
- After all checked, uncheck any sub → main unchecks in sync + force expand.
- Manually uncheck main → does not write back to subs (P5).
- Completion determination = all entries checked.

**Collapse rules**:

- Has unchecked entries → force expand.
- All checked & complete → collapse by default; can manually expand.
- Cards without sub-todos: no expand button; checking = complete = collapse.

**Completion badge** (three-color): when all items are checked, the title row shows a three-color "complete" badge (light brand-blue `#8C93FF` flag + brand-blue `#7276FF` flag + white check, 3 Path raw coordinates stacked + Viewbox scaling).

**Edit-rebuild migration**: creation time preserved as-is; star / pin preserved; check states inherited by per-line content comparison (main text changed → reset only main, a sub changed → reset only that row, new → unchecked by default).

### 10.2 Note cards

- Content too long (>240 chars) or containing line breaks → expand button; the expanded state `IsExpanded` is persisted.
- Context menu order: star → pin → send/unsend to desktop → edit → separator → delete.

### 10.3 Timed reminder

Todo / note card right-click "Set reminder" → card border gradient (brand-blue → reminder dark-red, linear RGB interpolation; start `PaperTheme.BrandColor` follows the paper theme, end `#8F3B3B` light / `#A04343` dark, progress = elapsed / total); **the border thickness interpolates continuously along the same progress (1px — same as path-page cards — to 3px, native double Thickness with no visible steps)** + system-level reminder + Toast + desktop reminder card (see 19).

### 10.4 Filtering & sorting

- Filter: mixed / todo / note (real filter by Visibility; drag disabled in the filtered view).
- Drag sorting: `Order` field persisted.
- New card placement: front of the non-pinned area (`AssignNewCardOrder`).

### 10.5 Card drag sorting (stable version reused across four pages)

- The real card stays in the list (brand-blue border + Opacity 0.35).
- The pointer-following is a ghost copy (RenderTargetBitmap screenshot Image, on an overlay Canvas with IsHitTestVisible=False).
- Drag animation is manual per-frame interpolation (async Task.Delay), Storyboard disabled.
- Auto-scroll uses `CompositionTarget.Rendering`.
- Drop constraint: pinned cards cannot be dragged; reset `_dropIndex` on the original position.

---

## 11. Records Page & Editor (DiaryPage / DiaryEditorPage)

Tab 4 ("Records"), hosting "HTML rich-text diary" + "Markdown document" dual formats.

### 11.1 List page (DiaryPage)

- Sorting: pinned first + modified time descending.
- Star / pin toggle is an incremental update (no list rebuild).
- MD document cards get a gold "document" badge (16px); HTML diaries get a "diary" badge.
- Filter: mixed / diary / document (integrated into the "Records" tab arrow, real filter, drag disabled in the filtered view).
- New entry: right-click the empty area → new document / new diary / import document.
- Export: right-click "Export ▸" submenu — HTML diary "Export MD (with images) / (without images)", MD document "Export Markdown (original)".

### 11.2 Editor (DiaryEditorPage)

**Editor routing** (both hosted by WebView2):

- `format=html` → WebView2 + Tiptap rich-text editor (verbatim, untouched).
- `format=markdown` → WebView2 + markdown-it rendering (`html:false` against XSS), Write / Split / Preview views (two independent switch buttons, see "MD view tri-state" below).

**HTML rich-text toolbar** (11 buttons): undo / redo / bold / italic / underline / text color / alignment / code block / horizontal rule / insert image / collapse (floating capsule toolbar).

**MD toolbar** (17 buttons: 16 commands + collapse): undo / redo / bold / italic / strikethrough / inline code / heading (a single button with a popup selector, H1–H4) / bullet list / ordered list / quote / link / image / code block / divider / table / clear formatting / collapse.

**MD view tri-state (Write / Split / Preview)**: a `MdViewMode` enum with `SetMdView` as the single state-machine entry (button on/off, JS dispatch, toolbar linkage, document-switch reset all centralized — no scattered branches). Entry = clicking the preview button opens an **even split**; "light-off" semantics: in split, clicking the code button turns its light off and enters pure preview, clicking the preview button enters pure code; in a pure state, clicking the dark button returns to split. A full-height divider drags **continuously from 0% to 100%** (CSS grid `--split` variable + 6px divider); dragging to either end returns to the pure state (decided by a pure C# function). **Split layout**: a single-row, three-column grid (`minmax(0,1fr)` row); **the title lives at the top of the source column and scrolls away with the source** (the preview column shows no title); the horizontal rule between them is removed (kept in write mode); the scrolling area spans the full window height; `#md-split-col` is the source column's scrolling container (title + sep + textarea, hidden scrollbar, an 80px tail), the textarea does not scroll itself (`overflow:hidden`, its height is set to content height by `autoResize`'s split branch), and the preview column carries the same 80px tail — the end of the document is never hidden behind the floating toolbar; **the title is editable in split view** (edits refresh the column's scroll range via `autoResize`). **Line-level following** (purely in the template layer, textarea is the single data source): blocks split on blank lines each carry their starting line number; a hidden mirror div measures per-line heights; the alignment formula pins the same line of both columns to the same horizontal line (the source side's conversion carries the title-block height constant `titleH`), the edited line stays put inside the viewport band, and the view scrolls back smoothly only when it is outside; edits re-render on a 150ms debounce anchored at the edited block; the collapse-restore cycle of `autoResize` saves and restores the column's scroll position (no jumping to the bottom on input). Toolbar buttons and undo/redo edit the source through `setRangeText`/`execCommand` (which never fire the input event); a single `syncAfterEdit()` immediately refreshes the height, the mirror and the preview. The left column hides its scrollbar, the right column keeps the brand scrollbar, and long lines / tables wrap to the column width. The HTML rich-text editor is untouched.

**Security**:

- HTML save / load is **double-sanitized** (`HtmlSanitizer` whitelist: b/strong/i/em/u/s/span/font/div/br/p/img/ul/ol/li/a/pre/code/hr/blockquote/h1-h6; strips all `on*` event attributes including entity-encoded variants, `javascript:` / `vbscript:` / non-image `data:` protocols).
- Titles are rendered as textContent plain text (against element-ification / scripting); capped at 120 characters (whitespace-trimmed, JS keydown/paste interception + C# fallback).
- Single-entry total image size cap of 20MB (defense against base64 inline-storage bloat).

**Save guards**:

- `_webViewReady=false` blocks saving (against content overwrite).
- JS execution failure returns null and abandons the save (against blank overwrite).
- On exit, save the editor's dirty content (Closing first cancels, then async-saves, then releases).
- Dirty check: title / body snapshot comparison; unchanged → no save / no "modified" prompt.

---

## 12. Settings & Tools Pages (SettingsPage / ToolsPage)

The settings surface is divided across two card-based pages: the settings page (preferences) and the tools page (data / connectivity / maintenance).

**Settings page cards**:

| Card | Function |
|------|------|
| Display mode (theme) | light / dark / follow system (storage + restart loop) |
| Language | five-language switch (storage + restart loop) |
| Custom tabs | check/uncheck the four tabs (keep at least 1) |
| Start on boot | registry HKCU Run key (shows the real state) |
| Global context menu | desktop / file context menu switch |
| Window exit behavior | exit directly / tray-resident |
| Privacy lock | set password / change password / turn off lock / warning — four dialogs |
| Auto-lock | idle timeout (5 / 10 / 30 / 60 minutes / never) + lock on Windows session lock + Lock Now hotkey |
| Quick Capture | global hotkey (Ctrl+Shift+N) + enable switch |
| Animations | animation toggle (confirm dialog + save + restart) |
| Edge menu | edge-menu side |
| Show welcome page | show the welcome page on every launch |
| Check for updates | user-clicked update check against the `latest.json` manifest |
| Official site | open novara.xin |

**Tools page cards**:

| Card | Function |
|------|------|
| Data overview | entries / groups / todo completion rate / storage usage + database health indicators (encryption status, latest backup, snapshot count, integrity, orphan references) (off by default; default-expanded once enabled) |
| MCP interface | master switch + per-client permission matrices + audit log viewer + configuration (see 16) |
| Sync | cross-device pairing / sync now / device center / local sync audit (see 17.2) |
| Snapshot | export the encrypted self-contained HTML viewer (see 17.1) |
| Workspaces | manage workspaces |
| Network activity | local-activity trail; shows the endpoint whenever an API-detection call goes out |
| Data backup | snapshot / restore / auto backup / encrypted `.novaenc` export & import |
| Data archive & restore | import / export (native / CSV / MD / HTML / PDF) |
| Reset vault | high-risk confirmation → delete three files & rebuild |

**Privacy lock four dialogs**:

- A set password: 6 characters entered twice consistently → write security.dat → encrypt in memory & flush immediately.
- B change password: verify the old password → **password-change transaction** (Reencrypt first, then swap security.dat).
- C turn off lock: decrypt to plaintext & write → delete security.dat.
- D warning: red text + red three-state confirmation button.

**Import/export**: plaintext exports carry a SHA-256 integrity header (dual-header detection keeps older MD5-headered files importable); encrypted `.novaenc` exports use a separate backup password. With a lock, both directions require password verification; import does not overwrite security.dat / lockout.dat; after import, ReloadPages + prompt to restart for language/theme changes to take effect.

---

## 13. Global Search (SearchPage)

Global search (Ctrl+K) covers five entity types: memo / file path / todo / note / diary.

### 13.1 Indexing

When the search page opens, an index is prebuilt once (`RebuildIndex`, lowercasing the searchable text of all non-soft-deleted entities); each subsequent Enter only traverses the index for matches, no more on-the-fly string concatenation.

### 13.2 Fuzzy search

- The query is tokenized by spaces; all words must match (AND) (`MatchesQuery`).
- Within a word, exact substring first, then **subsequence fuzzy** (`ContainsFuzzy`, `memo` hits `memorandum`, Chinese matches per character).

### 13.3 Sorting & rendering

- Relevance sorting: title hits first, within a group time descending.
- Chunked rendering: `ChunkedRender` splits into frames (8 cards per batch) to avoid one-shot reparent + animation jank.
- Source label: a brand-color small label at the card's top-right (memo / path / plan / diary / document).
- Source filter: mixed / memo / file / plan / diary / document.
- Click a result to jump + target card flash (scale pulse + brand-color border flash + restore the original color).

### 13.4 Command palette

Typing `>` as the first character switches the same input box into a command launcher: create memo / todo / note / diary / document, open the recycle bin or settings, lock now. Commands reuse the result-card rendering (icon + label), keyboard-navigable, with no match falling back to the search empty state.

---

## 14. Recycle Bin (TrashPage)

- Five entity types carry `IsDeleted / DeletedAt` for soft delete.
- TrashPage is an independent full page: mixed sorting (by deletion time) / restore / permanent delete / clear all.
- Each row's card has two buttons on the right: "Restore" (brand-blue border) / "Permanent delete" (red border).
- 7-day startup auto-cleanup of expired soft deletes (`TrashPage.CleanupExpired`).
- Groups do not enter the recycle bin (physically deleted, entries rescued to ungrouped first).
- Restore / export never include soft-deleted data.
- Restore clears the star / pin state (does not inherit relations).

---

## 15. Desktop Sticky Notes (StickNoteHost)

### 15.1 Architecture

`StickNoteHost.exe` is a **standalone resident process** (no main window, tray-resident). The main program only writes `stickies.json` + launches the Host.

```
stickies.json (data directory, avoids data.novadb's exclusive lock):
{
  theme, language,
  notes: [{ id, kind, title, content, dueTime, items }]
}
```

- `id` = the database `NoteCard.Id`.
- `kind` = note / todo / reminder.
- `items` = todo sub-items (`StickyTodoItem{ label, checked }`, carried when `kind=todo`, bidirectional sync).

### 15.2 Sync mechanism

- **Main program → Host**: add/delete/edit → write `stickies.json` → Host `FileSystemWatcher` listens (callback on a worker thread, must capture the UI thread's DispatcherQueue) → refresh the windows.
- **Content-driven lifecycle**: json has cards → auto-launch shows cards; all empty → auto-exit.
- **Host → main program** (reverse): todo checks write back to `stickies.json` (300ms debounce), the main program's watcher syncs the card updates.

### 15.3 Sticky note interaction

- Whole-card drag + 8px edge resize (pure XAML pointer events + `SetWindowPos`, **system drag loop disabled**: the compositor swallows messages).
- Lock & pin (TOPMOST, SetWindowPos refresh reinforcement in Activated).
- Pure color-block, borderless (`WM_NCCALCSIZE` full-bleed kills the client-area white band + DWM system corner rounding + DWM border color NONE); invisible in Alt+Tab (`TOOLWINDOW`).
- Theme / language follow: `stickies.json.theme/language` snapshot + watcher; the Host never restarts due to a theme change; **card color and size persist** (`stickies.json` `Color` / `W` / `H`, main-program and Host model copies locked in step).
- Edit-jump IPC: Host right-click "Edit" → write pending-edit.json + named event `Local\Novara.EditRequest(.Dev)` → the main program switches to the plan page and opens the edit dialog (auto-starts if not running, cold-start retry ~4s).

### 15.4 Reminder card

`kind=reminder + dueTime`; 300×180 appears at the bottom-right stacking leftward; countdown red text ticks every second; on due `MessageBeep×3` + Toast + manual pulse turns red → auto-close deletes data.

### 15.5 Card visuals

- **Pure color block, no border** (DWM border color NONE): background / text come from the selected **palette pair** (bg + 0xDD foreground, inner hairline border at 0x55 foreground).
- **24 self-contained palette colors** (paper-theme 4 + paper 10 + pure 10; each bg+fg pair is self-contained and does not follow the main-program theme); chosen via the right-click "Color" submenu; reminder cards skip the palette.
- Title stays brand-blue `#7276FF` (keeps the brand element).
- Todo card checkbox: checked classic brand-blue + white check, unchecked rounded faint border.

---

## 16. MCP Agent Interface

Novara provides a local MCP service so any MCP client (AI agent) can natively discover and call tools to read and write Novara data.

### 16.1 Architecture

```
MCP client (stdio)
    ↓ JSON-RPC
NovaraMCP.exe (pure forwarding stdio front end, hand-written JSON-RPC: initialize / tools/list / tools/call / ping)
    ↓ named pipe Novara.Mcp
Main process McpService (unlock gate → token auth → process approval → permission matrix → redaction → CRUD)
```

### 16.2 Tool list (16 tools)

| Category | Tools |
|------|------|
| Create | create_memo / create_todo / create_note / create_diary / create_path |
| Update | update_memo / update_todo / update_note / update_diary / update_path |
| Query | list_items / read_item / search_items / get_auth_status (zero-permission self-check) |
| Delete / restore | delete_item (soft delete; requires the client's delete bit AND the global master switch) / restore_item (requires the client's update bit) |

### 16.3 Security model

- **Privacy lock gate**: all requests are rejected while the database is locked.
- **Token auth**: the master switch is off by default; enabling it auto-generates a token (Base64Url 32B).
- **Per-client approval + permission matrix**: the first connection pops a confirmation; after approval, each client gets a 20-bit matrix (read / create / update / delete × five data types). New clients start read-only everywhere except memos; a mixed listing never leaks unreadable partitions.
- **Deletion master switch**: the global toggle is AND-ed with the client's own delete bit.
- **Audit log**: every call — including denied attempts — is recorded locally (process / time / tool / target / result), with length-capped, credential-masked fields; viewable from the MCP card.
- **Redaction**: sensitive fields (password / API Key) are redacted in output; `update` cannot tamper with existing sensitive fields, but can add new sensitive fields.
- **Write boundary**: `create` / `update` / `delete` (soft delete) / `restore_item` (update bit); the recycle bin is not exposed; `format` cannot be changed. Novara Space is not exposed through MCP at all — sealed items live in a separate encrypted store with its own password.

### 16.4 Settings page MCP card

Title + collapse / audit log / configure / master switch buttons + the authorization list panel (empty state with a centered hint, non-empty follows the content, each row = process + permission button + red revoke). After approving a client you land on its permission-matrix dialog; four further dialogs: configure (Key reset / JSON copy) / reset confirm / JSON select (JSON / prompt) / delete-permission confirm.

---

## 17. Connectivity Era (Snapshot, Sync, Self-Hosting)

The connected era covers Novara Snapshot, cross-device sync, and self-hosting productization. The connected-era contract is the single source for keys, envelope, and field whitelist.

### 17.1 Novara Snapshot
- Exports selected sections as one self-contained, always-encrypted HTML viewer, readable on any device.
- Container = `.novaenc` v4 (44-byte self-describing header as AES-GCM additional data, PBKDF2-SHA256 3,000,000 iterations, gzip payload) — the same versioned contract as encrypted backups.
- Every export requires a password (the privacy-lock password or an independent one) and always produces the encrypted container, whether or not the local vault is encrypted.
- Sources: `SnapshotViewer/` — `index.html` template plus `viewer.js` / `viewer.css` single sources, inlined back into one self-contained file on export; stable `decryptSnapshot` / `render` contract; TOTP computed locally in the browser.

### 17.2 Cross-Device Sync
- Engine (`Novara.Core/Services/Sync*.cs`): `SyncEngine` (one-round orchestration), `SyncPlanner` (pure decision: NoOp / Push / Pull / Conflict / WaitUnlocked / RestorePending / RollbackRejected), `SyncApiClient`, `SyncPayloadApplier` (applies remote payloads through the published `ImportBackup` path, machine-local settings retained), `SyncStateStore`.
- Server: `Novara.Sync.Server` (logic: `SqliteSpaceStore` / `FileSpaceStore`, `TokenAuth`, `RetentionPolicy`) + `Novara.Server` (host, `AssemblyName=NovaraSync`; REST endpoints and the `space` CLI). Ciphertext-only by contract: `If-Match` optimistic concurrency, superseded versions kept as conflict copies, no decryption ever.
- Web reader/editor: `Novara.Web/` hosted at `/web`; token and passphrase live in memory only, zero persistence.
- PC wiring: `Services/SyncService.cs` (session, timers, pairing) + device center + local sync audit (`SyncAuditLog`).

### 17.3 Self-Hosting and Update Check
- Official Docker image (multi-stage, non-root, `/data` volume, HEALTHCHECK) with `deploy/compose/` and a parameterized `deploy/Caddyfile` for automatic HTTPS.
- Server projects target **net10.0**; the desktop side and `Novara.Core` also target net10.0 (`Novara.Core` is the only shared layer).
- Ops CLI: `NovaraSync space create|list|show|delete|rotate-secret` (`--json` supported, exit codes 0 / 1 / 2).
- In-app update check: manual check plus an optional automatic check (off by default; at most once per 6 hours while the app is running). It fetches the static `latest.json` manifest from novara.xin, verifies the ECDSA signature over the manifest, and checks the SHA-256 before anything is installed.

### 17.4 What Syncs and What Never Leaves
- `SyncFieldPolicy.CloneForSync` whitelist: the five data partitions + workspaces + language/theme roam; MCP credentials, machine behavior, and one-time flags never sync.

---

## 18. Theme & Internationalization

### 18.1 Theme

- Theme tiers: **follow system / dark / light**, plus the **Paper tier** with four paper color schemes — **Cream / Almond / Kraft / Newsprint**; fresh installs default to Almond.
- Paper implementation: locks the light layout and rewrites the Paper palette into the in-memory Light theme dictionary at startup (`Themes/PaperTheme.cs`, `App.xaml` untouched). The stored literal is the Chinese string 类纸 · 〈款名〉 (inside the existing Chinese-literal storage family); a version that reads an unknown literal falls back safely to follow-system. A plaintext `paper.dat` hint carries paper colors to the pre-unlock lock screen. The implementation scales to N schemes (palette = data).
- All switching goes through a "store + restart" loop (**no runtime hot-swap**).
- `AnimationsEnabled` (animation toggle) and `EdgeMenuSide` (edge-menu side) are machine-local preference fields — never in the sync whitelist; the animation toggle follows a "confirm dialog + save + restart" loop.
- Dynamic color must go through `App.GetBrush(key)` (manually selects a dictionary by program theme); direct indexing of `Application.Current.Resources` is forbidden; caching Brush references is forbidden.
- Unified brand color `#7276FF` (`AppPrimaryButtonBrush` / `AppAccentBrush` / `AppDialogBorderBrush` same value in the three theme dictionaries).
- Three-tier button system: primary action blue (`#7276FF` → hover `#8C93FF` → pressed `#5855FF`), secondary outline, destructive red (`#CCFF4545` → `#FFFF4545` → `#CC3A3A`).
- Dialog buttons come in only three kinds: cancel (outline) / confirm blue / confirm red.
- Follow-system real-time linkage: `UISettings.ColorValuesChanged` + 500ms debounce + UiQueue marshal.

### 18.2 Internationalization (i18n)

- **C# static dictionary `AppResources.cs`** (5 languages, 5 dictionaries, keys fully aligned).
- `x:Bind` static method binding; MainWindow (does not support x:Bind) uses the Chinese original text + `Tag="Key"` runtime ApplyLocalizedTexts.
- Switch loop: settings language dropdown → persist → dialog confirm → restart to take effect (**no hot-swap**).
- Exception fallback: config corrupted → system language → Chinese; key missing → return the key placeholder, no crash.
- Follow system: `AppLanguage` empty = follow system, reads `GlobalizationPreferences.Languages[0]` mapping (zh-Hant/TW/HK/MO→zh-TW, zh-*→zh-CN, en→en-US, ko→ko-KR, ja→ja-JP, other→en-US fallback).
- English layout constraint: automatic width adaptation, no fixed hard widths, long text TextWrapping.

---

## 19. Reminder System

Three-layer reminder:

| Layer | Mechanism |
|----|------|
| In-app | todo / note card right-click "Set reminder", card border gradient (brand-blue `PaperTheme.BrandColor` → reminder dark-red: `#8F3B3B` light / `#A04343` dark, continuous RGB interpolation), popup on due |
| System-level | `ReminderScheduler` registers a one-shot task via `schtasks` (`/sd` date `yyyy/MM/dd`), at due time launches `Novara.exe --reminder <id>` |
| Toast | `ToastService` sends `AppNotification` (with a system sound), unpackaged front AUMID shortcut |

Data: `TodoCard` / `NoteCard` add `ReminderAt` (due time) + `ReminderSetAt` (set time).

- Border gradient: progress `p = (Now - ReminderSetAt) / (ReminderAt - ReminderSetAt)` clamped to 0~1, continuous RGB interpolation from brand-blue to the reminder dark-red (endpoints as in §10.3).
- Due popup: card content + "Got it", pops once only; click clears fields + deletes the task + restores.
- A running reminder is forwarded via the single-instance Mutex + `ReminderDueRequest` (pending json + named event); if not running, launch and parse the argument to show the reminder.
- Due already passed before boot → silently dropped (by design).
- Desktop reminder cards also hook Toast + `MessageBeep×3` + auto-close & delete on due.

---

## 20. Import & Export

| Format | Purpose | Notes |
|------|------|------|
| Native backup (.novabak) | full backup / restore | plaintext, with a SHA-256 integrity header (older MD5-headered files importable); with a lock, password verification required; import validates + rollback + Id dedup |
| CSV | memo import / export | compatible with KeePass / Bitwarden, three dialects, auto-detected |
| Markdown | summary / single entry / document original | read-only, cannot be imported |
| HTML collection | records page collection | brand logo + official site + tagline + print-friendly CSS |
| PDF collection | records page collection | offscreen WebView2 `PrintToPdfAsync` silent PDF conversion (A4) |

- Export is always plaintext; with a lock, password verification is required.
- Import does not overwrite `security.dat` / `lockout.dat`.
- Privacy lock change-password / turn-off-lock / forgot-password / reset / import / corruption-rebuild all add/remove the Windows Hello credential in sync.
- CSV export flow: double-confirmation dialog → FileSavePicker(.csv) → UTF-8 BOM write.
- CSV import flow: FileOpenPicker(.csv) → auto-detect the dialect → preview dialog → import (all to ungrouped, no automatic group creation).

---

## 21. API Three-Tier Detection

Memo-page API Key entries expose a three-tier detection system via the card's "Detect" button (menu entries, not the old single right-click action). Core logic lives entirely in `Novara.Core/Services/` (pure, unit-testable): `ApiProbeService` (tier 1, original) / `ApiChatClient` (shared chat client) / `ApiDiagnoseService` (tier 2) / `RelayProbeService` (tier 3) / `ProbeDataSetLoader` (probe dataset).

| Tier | Service | Cost | Purpose |
|------|---------|------|---------|
| Connectivity test | ApiProbeService (original) | 0 | Connectivity / key validation |
| Status diagnosis | ApiDiagnoseService | 1–3 requests | Reachability + balance presence (inferred) + metadata + latency/TTFT |
| Relay probe | RelayProbeService | 10+ requests | 8 probes + weighted score + 4-tier verdict |

- **Vendor identification**: dispatches templates by URL host keywords (OpenAI / OpenRouter / Anthropic / Gemini / Azure / Groq / Together / Perplexity / Zhipu / Qwen / DeepSeek / Moonshot / Mistral / SiliconFlow / StepFun / Xiaomi MiMo / Ollama + generic fallback).
- **Auth styles**: bearer / x-api-key / api-key / query / raw. Xiaomi MiMo uses an `api-key` header instead of a standard Bearer. The generic fallback chain is Bearer → bare key × multiple endpoints.
- **9 statuses**: success / wrong key / no quota / rate-limited / no endpoint / permission / server error / network error / unknown.

### Tier 2: Status diagnosis
- A reachability gate plus balance inference (error codes + message keywords such as `insufficient/quota/billing/balance/credit/arrears`), metadata, and latency/TTFT (forced streaming).
- Chat endpoint derivation (never hardcode `/v1`): models-endpoint parent + `/chat/completions`. Vendor prefixes differ (Zhipu `/api/paas/v4`, Qwen `/compatible-mode/v1`, Groq `/openai/v1`; Ollama and Azure OpenAI are handled specially).

### Tier 3: Relay probe (8 probes + scoring)
- 8 probes: identity (response-metadata `model` field — never ask "who are you"), capability benchmark (question set), format compliance, token billing, tool calling, hidden injection, response poisoning, long-context truncation.
- Weighted scoring (identity 0.20 / capability 0.20 / tool 0.15 / billing 0.15 / injection 0.10 / poisoning 0.10 / format 0.05 / truncation 0.05), skipped probes excluded and re-normalized; 4-tier verdict: trusted ≥90 / mostly-trusted ≥75 / suspicious ≥50 / high-risk <50.
- Anti-cheat: random nonce, a 2000 completion-token budget, 90s global timeout, per-probe fault tolerance, URL allowlist (anti-SSRF), and small-model recognition (capability/tool FAILs downgrade to WARN).
- Data-driven: probe questions and poisoning regexes live in `ProbeDataSet.json` (replaced at startup, no hot reload), with a built-in fallback.

### Security & logging
- `AllowAutoRedirect=false` against key cross-domain leak; key masked + error body redacted; `ConnectTimeout=5s`.
- Diagnostic log: `ApiChatClient` writes each chat to `%LocalAppData%\Novara\relay-probe.log` (timestamp / URL / status / usage / truncated body).

---

## 22. Window, Tray & Single Instance

- Default "exit directly"; tray-resident is optional (settings page dropdown).
- `AppWindow.Closing` interception: resident → Cancel + Hide; exit directly → save editor dirty content + SaveSync then release.
- **Single-instance mutex**: named Mutex (`Local\Novara.SingleInstance(.Dev)`) + FindWindow wake by title, the second instance exits silently; MCP background mode with no window sends a `ShowWindowRequest` wake signal.
- Context menu (desktop "Open Novara" + file / folder "Add to file path backup"): HKCU\Software\Classes user-level registry keys.
- Start on boot: HKCU Run key (triple validation: value exists + env vars expanded + exe exists; path quoted).
- Permanently removed from the settings page: change storage path / open storage directory / vault path migration (no underlying file entry points exposed).

---

## 23. Core Services in Depth

### Novara.Core (pure logic)

- **NovaraStore**: `Load` / `LoadWithPassword` / `SaveAsync` (SemaphoreSlim serialization + snapshot merge + 300ms debounce) / `SaveSync` / `EnableEncryption` / `DisableEncryption` / `Reencrypt` (rollback on failure) / `ExportBackup` (always plaintext + soft-delete filter) / `ImportBackup` (validate + rollback + normalize + Id dedup) / `ResetDatabase`; writes use tmp+Move atomic replacement + Flush(true).
- **CryptoService**: `Encrypt` (v1 CBC) / `Decrypt` + `EncryptGcm` / `DecryptGcm` (v2/v3 GCM), plus the v5 self-describing header (Argon2id or PBKDF2, SHA-256 integrity precheck, AAD over the header); PBKDF2-SHA256 3,000,000 iterations. Also `ExportBackup` (plaintext), `ExportBackupEncrypted` (`.novaenc` v4 container), and GZip decompression-bomb protection.
- **PasswordService**: `security.dat` dual salt + versioned password hash (V1 salted SHA256 → V2 PBKDF2-SHA256 3M) with constant-time comparison; `lockout.dat` (FailCount/Until/Enabled); `SetBaseDir` path injection.
- **ApiProbeService**: tier 1 — vendor identification + protocol matrix + error classification + redaction (see 21).
- **ApiChatClient**: shared chat client (OpenAI/Anthropic/Gemini protocols + streaming + usage/TTFT + chat-endpoint derivation).
- **ApiDiagnoseService**: tier 2 — reachability + balance inference + metadata + latency (see 21).
- **RelayProbeService**: tier 3 — 8 probes + weighted scoring + 4-tier verdict + anti-cheat (see 21).
- **ProbeDataSetLoader**: probe dataset loading + validation + built-in fallback.
- **McpLogic**: 16-tool pure logic (token auth / redaction / CRUD / restore / auth status), unit-testable.
- **CsvImportExportService**: export + parse (auto-detect three dialect headers + build fields by type template).
- **Loc**: i18n injection delegate.
- **CoreEnv**: data directory name (Debug/Release isolation).

### Services (UI-related)

- **StartupService**: registry HKCU Run key Enable/Disable/IsEnabled (triple validation).
- **StickySync**: `stickies.json` read/write (tmp+Move atomic + named mutex); `FindHostExe` (release = same directory; development = ascend up to bin); theme / language / send-to-desktop / clear; reverse-channel FileSystemWatcher.
- **ContextMenuService**: context menu registration (desktop + file/folder).
- **CrashLogger**: three-source exception logging (AppDomain/TaskScheduler/Application → logs\crash-*.txt, rolling 10 files + redaction).
- **AutoBackupService**: rolling snapshots + restore + periodic timer (byte-copies data.novadb).
- **McpService**: named pipe + auth + dispatch + unlock gate.
- **WindowsHelloService**: PasswordVault store/retrieve (resource="Novara"/userName="winhello") + UserConsentVerifier verification.
- **ToastService**: AppNotification Toast (unpackaged front AUMID + Register).
- **ReminderScheduler**: schtasks one-shot task registration.
- **ChunkedRender**: chunked rendering helper (DispatcherQueue low-priority per-frame).
- **HtmlSanitizer**: XSS whitelist sanitizer (extracted from DiaryEditorPage, reused by HTML export / MCP format=html).
- **Motion**: token-based animation layer — durations, easing factories, dialog show/hide transform channels, stagger wiring; every animation in the app draws from here.
- **DialogDepth**: dialog infrastructure — ThemeShadow attach, veil (fullscreen scrim) show/hide, optional blur/tint depth treatment for overlays.
- **GlobalHotkeyService**: global hotkeys — Quick Capture (Ctrl+Shift+N) and Lock Now (Ctrl+Shift+L).
- **NetworkActivityService**: local-only network trail; "Begin/End" sessions around user-triggered API calls drive the title-bar indicator.
- **CountdownBorder**: 30-second cooldown control used by destructive confirmations (hard delete / clear / reset).
- **RelayCommand**: minimal ICommand implementation (tray command binding).
- **EditRequest / AddPathRequest / ReminderEditRequest / ReminderDueRequest / ShowWindowRequest**: IPC requests (pending json + named event).

---

## 24. Build & Release

Release chain:

```
dotnet publish -r win-x64 --self-contained
  → manually add Novara.pri (without it, the app crashes with 0xc000027b on launch)
  → Inno Setup compile Installer\setup.iss
```

Key pitfalls (must follow):

- **Empty the publish folder first**: `dotnet publish -o` only overwrites same-name files and never deletes leftovers. A stale `Novara.pri` from a previous version combined with new DLLs misaligns the compiled XBF resources and crashes every modified page (`InvalidCastException` in generated code).
- **Novara.pri**: must be manually added after publish (the publish output does not include it); verify its mtime matches the DLLs' batch. Without it, the app crashes with `0xc000027b` on launch. On an x64-forced project the file lives under `bin\x64\Release\...`.
- **StickNoteHost ships as a full self-contained bundle**: publish the Host to a separate temporary directory, then copy the complete output (exe + dll + deps.json + runtimeconfig + native libraries) into a `Host\` subfolder of the publish directory. Shipping the bare `StickNoteHost.exe` apphost alone dies instantly on clean machines (Event 1023). `resources.pri` inside `Host\` is harmless; it must never appear at the publish root.
- **NovaraMCP independent publish**: a pure net10.0 console, `PublishSingleFile=true` + `SelfContained=true`, publish produces a single self-contained exe (no `resources.pri`). Copy only `NovaraMCP.exe` to the main program's publish directory.
- **Win2D check**: verify `Microsoft.Graphics.Canvas.dll` and `Microsoft.Graphics.Canvas.Interop.dll` are present in the publish folder (used by the blur treatments); a missing pair degrades silently.
- Uninstaller: delete the auto-start registry entry + before deleting `data.novadb`, first clear the Hidden|ReadOnly attributes.
- Data retention semantics: choosing "keep data" on uninstall leaves `%LocalAppData%\Novara` as-is; reinstall restores automatically.
- After clearing bin/obj, the first compile requires `dotnet restore` first (otherwise NETSDK1004).

---

## 25. Testing

`Novara.Tests` (xUnit) references `Novara.Core`, covering:

- Storage: zero-migration contract (Format field), encryption / decryption round-trip, corruption detection, import rollback.
- Security: password hash, lockout counting, password-change transaction.
- API probe: vendor identification, protocol matrix, error classification.
- MCP logic: token auth, CRUD, sensitive-field redaction.
- CSV: three-dialect parsing, field mapping.

The pure-logic layer (`Novara.Core`) has no WinUI dependency, guaranteeing independent unit testing.

---

## 26. Directory Structure

```
Novara/
├── App.xaml / .cs             entry: MainWindow singleton, GetString/GetBrush/CreateGeometry, single instance, UiQueue
├── MainWindow.xaml / .cs      main window: title bar + 4-page navigation + welcome page; tray/restart/close exit; IPC handler
├── IconData.cs                all SVG icon paths + GroupIconKeysInOrder selector order
├── AppResources.cs            5-language static dictionary (i18n)
├── Themes/
│   ├── DesignSystem.xaml      colors/radius/spacing/fonts (theme dictionary)
│   └── Controls.xaml          common control styles (buttons / GlassMenuFlyout, etc.)
├── Novara.Core/
│   ├── Models/                MemoGroup / MemoEntry / EntryField / FilePathEntry / TodoCard /
│   │                          NoteCard / DiaryEntry / AppSettings / NovaraDatabase
│   └── Services/              NovaraStore / CryptoService / ApiProbeService / ApiChatClient /
│                              ApiDiagnoseService / RelayProbeService / ProbeDataSetLoader /
│                              PasswordService / McpLogic / CsvImportExportService / Loc / CoreEnv
├── Novara.Tests/              xUnit unit tests
├── Services/                  UI services: StartupService / StickySync / ContextMenuService / CrashLogger /
│                              AutoBackupService / McpService / WindowsHelloService / ToastService /
│                              ReminderScheduler / ChunkedRender / HtmlSanitizer / RelayCommand, etc.
├── Pages/
│   ├── BasicMemoPage         memo page
│   ├── FilePathPage          program and script launcher page
│   ├── PlanPage              plan page (todo + note)
│   ├── DiaryPage             records list page
│   ├── DiaryEditorPage       records editor (WebView2 rich text + Markdown)
│   ├── SettingsPage          settings page
│   ├── LockScreenPage        lock screen page
│   ├── SearchPage            global search page
│   ├── TrashPage             recycle bin page
│   └── ToolsPage             tools page (data overview / MCP / sync / snapshot / backup / archive / reset)
├── StickNoteHost/             desktop sticky note standalone process
├── NovaraMCP/                 MCP stdio front end (single-file publish)
├── Novara.Server/             self-hosted sync server host (ASP.NET Core, single-file publish)
├── Novara.Sync.Server/        sync server logic library
├── Novara.Web/                web reader/editor (hosted at /web)
├── SnapshotViewer/            snapshot HTML viewer source (index.html + viewer.js/css)
├── deploy/                    Docker compose + Caddy deployment files
├── docs/                      public documentation
├── .github/                   GitHub metadata (issue / PR templates)
├── DiaryEditorJs/             WebView2 editor bundle (Tiptap + markdown-it)
├── Installer/                 Inno Setup install script
└── Assets/                    icons (ico / png / svg logo)
```

---

## 28. Coding Style

The project follows the [Microsoft C# coding conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions) and the [.NET Framework Design Guidelines](https://learn.microsoft.com/en-us/dotnet/standard/design-guidelines/) as the base style. The build is kept warning-free and CI enforces the floor (coverage gate, dependency and licence gates). Beyond the base style, the project-specific rules are:

- **Nullable and implicit usings are enabled**; file-scoped namespaces (`namespace X;`) everywhere; four-space indentation.
- **No `x:Bind` for display text.** Text shown to the user is assigned via `x:Name` + code (the `App.GetString` static dictionary), because the XAML compiler can disable a `x:Bind` binding and blank the text. `x:Bind` remains fine for non-text bindings.
- **Brushes and resources go through the accessors.** UI code takes brushes via `App.GetBrush("AppResourceKey")`; never index the resource dictionary directly, never hardcode a colour that exists as a resource. XAML uses `{ThemeResource ...}`.
- **Danger red and brand blue are dual-track**: the classic palette and the paper palettes define the same resource keys with different values. New code references the keys (`AppDanger*`, `AppPrimaryButton*`), never a hex literal.
- **Buttons carry a template.** A `Button` with a raw `Background` and no `ControlTemplate` flashes the system hover colour; use the shared styles in `Themes/Controls.xaml` (`NovaraPrimaryButtonStyle`, `NovaraOutlineButtonStyle`, `NovaraDangerButtonStyle`, `NovaraIconButtonStyle`) or provide a full template.
- **Storage values are language-neutral.** Chinese string literals are written to the data file as-is; UI strings come from the five-language dictionary in `AppResources.cs` (all five language blocks must gain or lose a key together).
- **Every user-visible behaviour change ships with a test.** Major new functionality lands together with xUnit tests in `Novara.Tests`; CI keeps the suite green and the coverage floor enforced.
- **Comments are sparse and state constraints**, not narration — the surrounding code is expected to explain itself.

---

## 27. Version History

| Version | Date | Content |
|------|------|------|
| 2.0 | 2026-08-07 | Four tabs + settings page + privacy lock; encrypted storage / tray / theme / bilingual |
| 3.0 | 2026-08-12 | Desktop sticky notes, global search (Ctrl+K), AES-256-GCM upgrade + long passwords, five languages, card recycle bin, system-level reminders, global context menu |
| 4.0 | 2026-08-18 | Card drag sorting, todo desktop bidirectional sync, diary MD export, API detection upgrade, chunked rendering / crash log / data backup / write debounce, unit-test engineering |
| 5.0 | 2026-08-19 | Records page repositioning (Format field + MD editor), MCP Agent interface (14 tools), Windows Hello unlock |
| 5.1 | 2026-08-29 | MCP audit log, Auto-Lock & Lock Now, SHA-256 export headers |
| 5.2 | 2026-08-29 | Encrypted backup export/import (`.novaenc`), sync-lock livelock fix |
| 5.3 | 2026-08-31 | KDF hardening (format v3, 3,000,000 iterations), Agent Permission Center, TOTP, secret generator, command palette, database health check, Host full-bundle deployment |
| 6.0 | 2026-09-06 | Motion design system, Workspaces, Quick Capture, network activity indicator, welcome tour; five full verification rounds (~250 fixes) and MCP security hardening |
| 6.1 | 2026-09-06 | Fix: new empty memo groups no longer disappear under the no-filter view; explicit toast while a workspace is active |
| 6.2 | 2026-09-07 | Small-window dialog adaptation across all pages; full-page scrolling note dialog; infinite icon-ring pickers; editor body placeholder; region-based memo pinning with ownership-change mark stripping; incremental verification round (4 fixes) |
| 7.0 | 2026-09-10 | **The connected era begins**: Novara Snapshot: encrypted self-contained HTML viewer export (`.novaenc` v4 container), read-only browser viewer with local TOTP, light/dark theme, mandatory encryption gate, deployment guide (novara.xin) |
| 8.0 | 2026-09-19 | **Cross-device sync**: end-to-end encrypted sync through a self-hosted server bundled with the installer (versioned ciphertext storage, token auth, device registration and revocation); web reader with limited editing and re-encrypted upload; library-level conflict handling that keeps the overwritten version; device center and local sync audit; multi-round pre-release verification of the whole codebase |
| 9.0 | 2026-09-28 | **One-command self-hosting**: official Docker image, compose + Caddy automatic HTTPS, ops CLI (space list/show/delete/rotate-secret), server runtime upgraded to .NET 10, desktop sticky-note redesign, in-app update check; two-round pre-release verification |
| 9.1 | 2026-09-29 | Hotfix — TOTP row freeze root-caused to the WinUI 3 managed-wrapper GC pitfall (registry back to strong references), smoother TOTP progress bar, drag-drop smoothness, cooldown confirm-key first-frame flash, settings-page brand-color states |
| 9.2 | 2026-09-30 | Hotfix — reminders fire with the app closed (Task Scheduler COM, locale-independent start boundary, battery gate off, explicit per-user task SD), reminder border gradient reworked (brand-blue to dark red, per-second), urgent reminders rise below pinned, breathing border on the due dialog, danger-red single source with per-palette softening on paper themes, update-button reminder dot |
| 9.3 | 2026-10-07 | Hotfix — first-run wizard rebuilt as a full-screen seven-page tour (ink-drop finale; the welcome screen dissolves from the clicked point), diary/document editor failure diagnostics (cause classification, copyable detail, retry, runtime link, logging) so a missing or damaged WebView2 runtime no longer fails silently, editor initialization hardened (cached environment object plus a re-entrancy guard, ending the "already initialized with a different CoreWebView2Environment" error), wizard mixed-language fix on non-Chinese systems |
| 9.4 | 2026-10-08 | Performance and hardening — PBKDF2 key-derivation cache (encrypted-library saves drop from ~330 ms to sub-millisecond), three low-end-machine hot paths removed (registry reads per card, per-second brush rebuilds, password operations off the UI thread), password dialogs locked while in flight, reminder border kept across drags, self-hosted server write-fence against cross-process delete races plus CLI fixes (dash-leading space ids, exit-code contract, unknown-command rejection), compose default tag back to latest |
| 10.0 | 2026-10-08 | **Trusted foundation**: Markdown split preview with line-level following; releases signed keyless with Sigstore (container image and installer); reproducible builds (exact SDK pin, NuGet lock files restored in locked mode, Release path mapping, a two-publish byte comparison in CI); public bilingual threat model; code signing policy; dependency, licence and coverage gates in CI |
| 10.1 | 2026-10-09 | Hotfix — pickers in elevated instances fixed for good (all file/folder/save dialogs moved to native Win32 dialogs); the invalid-path Open button always responds with an explanation; the plan-page reminder border thickness now gradients continuously with its color (1→3px); semantic toasts (errors show a danger-red cross via the AppDanger dual-track, successes keep the brand-blue check, ~50 call sites marked); keyless Sigstore signatures ship (signature.bundle attached to the release) |
| 10.2 | 2026-10-10 | Polish — Markdown split view reworked (title moved into the source column scrolling with it, horizontal rule removed, full-height scrolling area, an 80px tail in both columns, the title editable in split view, line-level following with a titleH constant offset); toolbar buttons and undo/redo now refresh the preview instantly (setRangeText/execCommand never fire the input event, unified syncAfterEdit); typing in split view no longer jumps to the bottom (autoResize saves/restores the column scroll position) |
| 10.3 | 2026-10-11 | Fix — native save dialogs append the selected file type's default extension, with a final guard before writing, restoring extensions across all 12 export/backup paths (a 10.1–10.2 regression; files exported by those versions are intact and only need the extension added by hand) |
| novara11 (11.0) | 2026-10-19 | **Hardened**: desktop on .NET 10; v5 database container (Argon2id + self-describing parameters + unlock-free SHA-256 precheck); partition-level incremental sync uploads; ECDSA-signed update manifests (fail-closed); snapshot integrity manifests with GFS-tiered retention; optional in-app auto update check (off by default); 96 dialogs converged on 5 adaptive width tiers; the deep-probe flow split into two dialogs; some 470 defects fixed in multiple codebase-wide review passes |
| novara11.R1 (11.1) | 2026-10-22 | **Editor hotfix**: HTML image insertion restored (correct `IShellItemArray` + multi-select), multiple images insert in one go, image selection clears on outside/title/Esc, toolbar commands keep focus in the editor; no data, runtime or protocol changes |
| novara12 (12.0) | 2026-10-28 | **Interaction rework ("mind and hand in concert")**: card folding capsules on the memo and plan pages (a 750 ms long-press separates title clicks from drags); display modes with follow memory, where manual folds persist across restarts and roam via encrypted sync as optional fields; live file/folder property lines on the path page (stall watchdog, three workers, hover details, open-file button); on-card API detection button; persistent "n todos · m done" progress on every todo card; press-continuity motion overhaul; plan-page drag computed from a layout cache |
| novara13 (13.0) | 2026-11-20 | **Novara Space and time capsules**: a separate password-protected encrypted store under `%LocalAppData%\Novara\seal` (own Argon2id-wrapped key, AES-256-GCM containers, independent lockout, local-only; excluded from search, sync, MCP, snapshots and the recycle bin); time capsules from one minute to forty years with rollback detection; `.novabundle` export/import; 16 MCP tools (`restore_item`, `get_auth_status`); eight-page first-run guide; welcome sand-shatter with 100,072 particles; reliability pass across backups, sync, the space and the web reader |
| novara14 (14.0) | 2026-12-08 | **The launcher update ("no tool too small to perfect")**: the file page becomes a program and script launcher (single launch button, gold divider for runnable types, launch config: arguments / working directory / always-admin, right-click run variants, error-classified toasts); API key tools reworked (model ID retired from the form, on-demand official model list with read-only and single-select tiers, stars instead of delete, custom IDs kept); probe dataset v3 with numeric expected values and user-dataset precedence; the lock screen's 13.x auto-probe removed (Enter-only submit, uniform 30-minute lockout); the installer kills all four processes right before file copy |
| novara14.R3 (14.3) | 2027-01-02 | **Installer permissions fix**: new installations default to the current user without an elevation prompt, with an install-mode dialog for all-users installs; upgrades keep the previous install mode (no duplicate copy); no app or data-format changes |
| novara14.R2 (14.2) | 2026-12-31 | **In-app update fix**: the download write handle is now closed before SHA-256 verification, fixing the in-app update that failed after the progress bar reached 100% with a sharing violation; in-app contact address and public documentation moved to `novaraxin@163.com` |
| novara14.R1 (14.1) | 2026-12-16 | **Stability and privacy update**: memo edit reliability (dialog opens before dynamic layout, retries, no half-filled form); MCP write rollback and single data-thread consistency, current-user pipe, connection cap, audit fsync, key-cache fingerprint; remote diary image privacy (blocked by default, guarded image-only loader, chunked display); PowerShell launch for `.ps1`; privacy-lock welcome copy and contact email |

---

> Novara is designed around "local-first, simple, and private". All data belongs to the user and never leaves the machine — and whatever does leave (snapshots, and cross-device sync) is encrypted end-to-end, with servers handling ciphertext only.
