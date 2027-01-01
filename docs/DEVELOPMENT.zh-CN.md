# Novara 开发手册

<p align="center"><a href="DEVELOPMENT.md">English</a> · <strong>简体中文</strong></p>

> 本文档面向开发者与深度用户，完整介绍 Novara 的架构设计、核心机制与每一页的具体实现。
> 官网：<https://novara.xin> · 仓库：Novara-owner/Novara-Vault

---

## 目录

1. [项目简介](#1-项目简介)
2. [技术栈](#2-技术栈)
3. [解决方案结构](#3-解决方案结构)
4. [存储与数据模型](#4-存储与数据模型)
5. [安全与加密](#5-安全与加密)
6. [隐私锁与锁屏页](#6-隐私锁与锁屏页)
7. [欢迎页](#7-欢迎页)
8. [备忘页（BasicMemoPage）](#8-备忘页basicmemopage)
9. [程序与脚本启动器页（FilePathPage）](#9-程序与脚本启动器页filepathpage)
10. [计划页（PlanPage）](#10-计划页planpage)
11. [记录页与编辑器（DiaryPage / DiaryEditorPage）](#11-记录页与编辑器diarypage--diaryeditorpage)
12. [设置页与工具页（SettingsPage / ToolsPage）](#12-设置页与工具页settingspage--toolspage)
13. [全局搜索（SearchPage）](#13-全局搜索searchpage)
14. [回收站（TrashPage）](#14-回收站trashpage)
15. [桌面便签（StickNoteHost）](#15-桌面便签sticknotehost)
16. [MCP Agent 接口](#16-mcp-agent-接口)
17. [互联时代：快照、同步与自托管](#17-互联时代快照同步与自托管)
18. [主题与国际化](#18-主题与国际化)
19. [提醒系统](#19-提醒系统)
20. [导入与导出](#20-导入与导出)
21. [API 三入口检测](#21-api-三入口检测)
22. [窗口、托盘与单实例](#22-窗口托盘与单实例)
23. [底层服务详解](#23-底层服务详解)
24. [构建与发布](#24-构建与发布)
25. [测试](#25-测试)
26. [目录结构](#26-目录结构)
27. [版本历史](#27-版本历史)
28. [编码风格](#28-编码风格)

---

## 1. 项目简介

Novara 是一款**本地优先的个人知识管理四合一工具**（Windows 桌面应用，基于 WinUI 3）。

四大标签页 + 设置页 + 可选隐私锁：

| 标签页 | 功能 |
|--------|------|
| **备忘** | 分组管理账号 / 密码 / API Key / 邮箱 / 网站 / 银行卡 / WiFi / 证件 / 自定义等条目；字段行一键复制、TOTP 两步验证、星标置顶、API 连通检测 |
| **程序与脚本启动器** | 登记程序 / 脚本 / 文件 / 文件夹路径；单启动按钮（参数 / 起始目录 / 始终管理员可配）、可运行卡金色分隔线、存在性检测（品牌蓝 / 红） |
| **计划** | 待办 + 便签卡片（星标 / 置顶 / 排序 / 展开）；「发送到桌面」独立便签；时间提醒 |
| **记录** | 富文本日记（HTML）+ Markdown 文档双格式编辑器、时间线回顾、筛选 |

核心设计理念：

- **本地优先**：所有数据存本地单文件（`%LocalAppData%\Novara\data.novadb`），无云同步、无遥测。
- **可选加密**：AES-256-GCM，v5 用 Argon2id、旧格式用 PBKDF2；隐私锁开启时整库加密。
- **隐私锁**：可选，锁屏密码 + 连续 5 次失败锁定 30 分钟；支持 Windows Hello 解锁。
- **五语言**：中文简体 / 中文繁体 / English / 한국어 / 日本語。
- **主题**：浅色 / 深色 / 跟随系统 + 类纸档（四款纸色）。
- **桌面便签**：独立进程 `StickNoteHost`，主程序「发送到桌面」联动。
- **MCP 接口**：对外提供 16 个工具的本地 MCP 服务，供 AI Agent 读写数据。
- **单文件分发**：.NET 自包含 + Inno Setup 安装向导。

---

## 2. 技术栈

| 层 | 技术 |
|----|------|
| UI 框架 | WinUI 3（Microsoft.WindowsAppSDK 2.5.1） |
| 运行时 | .NET 10（`net10.0-windows10.0.26100.0`，最低 Windows 10 2004；Windows 10 已结束支持） |
| 语言 | C# |
| 富文本编辑器 | WebView2（Tiptap 富文本 + markdown-it Markdown） |
| 托盘 | H.NotifyIcon.WinUI |
| 存储 | 单文件 JSON（`NovaraStore`），可选 AES-GCM 加密 |
| 桌面便签 | 独立进程 `StickNoteHost`（FileSystemWatcher 同步） |
| MCP | `NovaraMCP.exe`（stdio 前端）+ 命名管道 |
| 同步服务端 | ASP.NET Core 10 minimal API（`Novara.Server`，单文件自包含；SQLite + 文件系统存 blob） |
| HTML 解析 / 净化 | AngleSharp |
| 测试 | xUnit（`Novara.Tests`，引用纯逻辑库 `Novara.Core`） |
| 构建 | MSBuild / `dotnet publish` 自包含；安装包 Inno Setup |

---

## 3. 解决方案结构

解决方案 `Novara.slnx` 包含七个工程：

```
Novara/
├── Novara.csproj        主程序（WinUI 3 UI 层）
├── Novara.Core/         纯逻辑库（net10.0 无 WinUI，可被 xUnit 引用）
├── Novara.Tests/        xUnit 单元测试
├── StickNoteHost/       桌面便签独立进程（无主窗口、托盘常驻）
├── NovaraMCP/           MCP stdio 前端（纯 net10.0 控制台，单文件发布）
├── Novara.Server/       自托管同步服务端宿主（ASP.NET Core 10，单文件发布）
└── Novara.Sync.Server/  同步服务端逻辑库（空间存储、token 鉴权、保留策略）
```

**分层原则**：

- `Novara.Core` 是「纯逻辑」层：Models / CryptoService / ApiProbeService / ApiChatClient / ApiDiagnoseService / RelayProbeService / ProbeDataSetLoader / PasswordService / NovaraStore / McpLogic / CsvImportExportService / Loc / CoreEnv，以及封存子系统（`SealService`、`SealIndex`/`SealJournal`、`SealContainer*`/`SealBundle*`）。无任何 WinUI 依赖，可独立单测。
- 主工程 `Services/` 是「UI 相关服务」：StartupService / StickySync / ContextMenuService / CrashLogger / AutoBackupService / McpService / WindowsHelloService / ToastService / ReminderScheduler / ChunkedRender / HtmlSanitizer / DialogDepth / Motion / GlobalHotkeyService / NetworkActivityService / CountdownBorder / RelayCommand 等。
- `Novara.Sync.Server` 是同步服务端的逻辑：`TokenAuth`（token 哈希、常量时间比较、失败限速）、`SqliteSpaceStore` / `FileSpaceStore`（带版本号的密文存储）与 `RetentionPolicy`。`Novara.Server` 是它的薄 ASP.NET Core 宿主加 `space` 命令行。两者面向 `net10.0`，无 WinUI 依赖；桌面端与 `Novara.Core` 同样面向 `net10.0`。
- `Pages/` 是十一个页面：BasicMemoPage / FilePathPage / PlanPage / DiaryPage / DiaryEditorPage / SettingsPage / LockScreenPage / SearchPage / TrashPage / ToolsPage / SealPage。

**核心解耦方式**：

- **i18n 注入**：`Novara.Core` 通过 `Loc.T` 注入主程序的 `App.GetString`，逻辑库不直接依赖 UI 资源。
- **数据目录注入**：`CoreEnv.DataDirName` 提供数据目录名（Debug 为 `Novara-Dev`，Release 为 `Novara`），实现开发 / 发布环境隔离。

---

## 4. 存储与数据模型

### 4.1 统一单文件

所有用户数据存 `%LocalAppData%\Novara\data.novadb`，内部是固定 JSON 结构，含七大隔离分区：

| 分区 | 内容 | 对应模型 |
|------|------|---------|
| `DiaryItems` | 日记 / Markdown 文档 | `DiaryEntry` |
| `PathBackupItems` | 路径备份条目 | `FilePathEntry` |
| `TodoCards` | 待办卡片 | `TodoCard` |
| `NoteCards` | 便签卡片 | `NoteCard` |
| `MemoGroups` | 备忘分组 | `MemoGroup` |
| `MemoEntries` | 备忘条目 | `MemoEntry` |
| `AppSettings` | 应用设置 | `AppSettings` |

**硬约束：禁止跨分区查询**：各页只读写对应分区。

### 4.2 文件头格式

文件头固定 22 字节：

```
[4B "NOVA"] [1B version] [1B 加密标记] [16B MD5]
```

- 数据体明文 = JSON；加密 = GZip + AES。
- 写入后设置 `Hidden | ReadOnly` 属性，独占锁保护。

### 4.3 读写机制

- **启动**：一次性全量加载进内存（`App.Store` 静态单例）。
- **写盘**：每次增删改都立即在后台异步完整落盘，由 `SemaphoreSlim` 串行 + 最新快照合并 + 300ms 去抖 + `Task.Run`；写盘用 `tmp + Move` 原子替换 + `Flush(true)`。
- **退出**：强制同步兜底（`SaveSync`）。
- **安全阀**：加密 / 损坏状态下禁止 `Save`（防覆盖）。
- **启动检测**：文件不存在 → 静默新建空白库；损坏 → 弹窗确认后删三文件重建。

### 4.4 数据模型详解

**MemoGroup（备忘分组）**：`Id` / `Name` / `IconKey` / `CreatedAt` / `IsStarred` / `IsPinned`。分组物理删除（不进回收站），删除前组内条目先救援为独立条目。

**MemoEntry（备忘条目）**：`Id` / `GroupId`（外键，null=未分组）/ `Name` / `Type` / `KeyInfo` / `Fields`（`EntryField` 列表）/ `IconKey` / `CreatedAt` / `IsStarred` / `IsPinned` / `IsDeleted` / `DeletedAt` / `WorkspaceId` / `Protocol`（API 检测成功状态）。

**EntryField（条目字段）**：`Label` / `Value` / `CanCopy`（是否可一键复制，敏感字段为 true）。

**FilePathEntry（路径条目）**：`Id` / `Name` / `Path` / `Note` / `CreatedAt` / `IsStarred` / `IsPinned` / `IsDeleted` / `DeletedAt` / `WorkspaceId`，外加启动字段 `LaunchArguments` / `WorkingDirectory` / `AlwaysUseArguments` / `AlwaysAdmin`（旧记录按默认值读取）。（路径页顺序 = UI 列表顺序，无独立 `Order` 字段。）

**TodoCard（待办）**：`Id` / `Title` / `IconKey` / `MainText` / `SubTexts` / `CheckedStates` / `CreatedAt` / `IsStarred` / `IsPinned` / `IsDeleted` / `DeletedAt` / `Order` / `ReminderAt` / `ReminderSetAt` / `WorkspaceId`。

**NoteCard（便签）**：`Id` / `Title` / `IconKey` / `Content` / `CreatedAt` / `IsStarred` / `IsPinned` / `IsDeleted` / `DeletedAt` / `Order` / `ReminderAt` / `ReminderSetAt` / `WorkspaceId`。

**DiaryEntry（日记/文档）**：`Id` / `Title` / `Content` / `CreatedAt` / `ModifiedAt` / `IsPinned` / `PinnedAt` / `IsStarred` / `IsDeleted` / `DeletedAt` / `Order` / `Format`（"html"=富文本日记默认 / "markdown"=MD 文档，零迁移）/ `WorkspaceId`。

**AppSettings（设置）**：主题 / 语言 / 自启 / 右键菜单 / 关闭行为 / 可见标签页 / 隐私锁 / 自动锁定 / 欢迎页与首启导览 / 备份 / MCP（总开关、逐客户端权限矩阵、审计设置）/ 工作区 等。

### 4.5 数据约定

- **备忘分区**：扁平列表 + 外键关联（`MemoGroup.Id` / `MemoEntry.GroupId`，null=未分组），禁止嵌套。删除分组时组内条目 `GroupId` 置 null（救援为独立条目）。
- **存储值语言无关**：内部枚举 / 状态值（Type、Theme、CloseBehavior、VisibleTabs）**维持中文字面量落盘**，显示文案由 UI 层翻译。未来版本禁止向存储写入语言相关字面量。
- **软删除**：五类实体（备忘条目 / 路径 / 待办 / 便签 / 日记）均加 `IsDeleted / DeletedAt` 软删，进回收站。
- **排序**：待办 / 便签 / 日记用 `Order` 字段（0 = 未手动排序走时间倒序；>0 = 用户拖拽排定顺序）。
- **工作区**：五类实体均携带 `WorkspaceId`（空 = 未分配）。工作区本身存于 `AppSettings` 的扁平列表，是虚拟筛选层，不是存储层级。
- **新卡片落位**：新建卡片一律插「非置顶区最前」（置顶卡之后、普通卡之前）。

---

## 5. 安全与加密

### 5.1 加密算法

- **加密**：AES-256-GCM（v2 头结构；加密参数由版本字节隐含）。nonce 12 字节 + tag 16 字节，认证靠 GCM tag，MD5 字段置零不校验。
- **密钥派生**：**Argon2id**（m=64 MiB、t=3、p=1，参数写在头部，今后调参不必再换版本字节）。旧格式沿用 PBKDF2-SHA256，**3,000,000 次迭代**（参考机解锁约 340 ms）。旧格式数据库解锁后可一次性选择升级 v5；拒绝后不再弹，设置页保留手动入口。
- **旧版兼容**：旧版 AES-CBC 数据（v1）解锁后自动迁移到 v2 GCM。

### 5.2 版本矩阵

| 版本 | 含义 |
|------|------|
| v1 明文 | 恒为 v1（2.0 兼容），无加密 |
| v1 CBC | 2.0 旧加密，解锁后弹一次迁移确认 → 升级 v2 |
| v2 GCM | GCM + 100,000 次 PBKDF2（旧格式） |
| v3 GCM | GCM + 3,000,000 次 PBKDF2 |
| v5 | 自描述头（63 B）：Argon2id（m=64 MiB、t=3、p=1）或 PBKDF2，SHA-256 完整性预检，AAD 绑定头部，是现行方案；**早于 v5 的旧版本无法读取** |

### 5.3 密码哈希独立存储

密码哈希存独立明文小文件 `security.dat`（双盐：哈希盐 + 派生盐），**不随库加密**：因为锁屏阶段无密钥可读。哈希格式版本化：V1 = 加盐 SHA-256（旧文件兼容），V2 = PBKDF2-SHA256 3,000,000 次迭代（新文件；旧文件首次验证成功后静默自动升级）。

### 5.4 改密事务

改密是**事务**：先重加密 `data.novadb`（`Reencrypt`）再切 `security.dat`，任一步失败保持双文件密码一致。忘记密码 = 清空全部数据重建空库，无后门。

---

## 6. 隐私锁与锁屏页

### 6.1 启动验证流程

```
读加密标记
  ├─ 明文 → 直接加载 → 进主界面
  └─ 加密 → 读 security.dat → 显示锁屏页（跟随系统主题）
           → 验密 → 派生密钥解密加载 → 读 AppSettings 全局刷新 → 进主界面
```

### 6.2 锁屏页（LockScreenPage）实现

**布局**（垂直居中 StackPanel）：

- 「隐私锁」标题（主题色，跟随主题）。
- 密码输入框（单个 PasswordBox，长密码，自定义模板让文字垂直居中 + Reveal 眼睛 + 占位符）。
- 「Windows Hello 解锁」文字（仅开启 Hello 时显示，品牌色，可点击，呼吸动效）。
- 解锁按钮（圆形品牌蓝按钮，箭头图标）。
- 「忘记密码」文字（页面最底部，距底 30px）。

**核心逻辑**：

- **密码提交**：回车 / 解锁按钮 → `VerifyAsync` → `LoadWithPassword`。
- **提交**：密码一律回车 / 解锁按钮提交。仅键入不会触发解锁尝试；每次显式提交都计数，30 分钟锁定预算统一执行。
- **错误反馈**：错误红闪震动（`ShakeAndFlashAsync`），解锁成功后内容飞走动画（`PlayExitAnimation`：标题左移 -240、输入框右移 +240、Windows Hello 文字左移、忘记密码下移）。
- **5 次锁定**：连续 5 次错误 → 红色倒计时呼吸（30 分钟，`lockout.dat` 持久化重启恢复）。
- **窗口失焦清空密码**（防旁观，规则 G13）。
- **Windows Hello 解锁**：点击「Windows Hello 解锁」→ `RequestVerificationAsync` 弹原生 Hello → `PasswordVault` 读回密码 → `LoadWithPassword` 复用解锁链路。失败复用 `ShakeAndFlashAsync`。开启时自动尝试一次（延迟 1s，等入场动画）。
- **忘记密码**：确认弹窗 → 清空三文件 → 重建空白明文库。

---

## 7. 欢迎页

欢迎页是首次启动（或开启「欢迎页展示」时）的全屏覆盖层。

**布局**：

- Logo（品牌图片，居中）。
- 「Novara」标题（双层：阴影文字 + 主文字，Century Gothic 80px）。
- 副标题（品牌宣传语，宽字距）。
- 「点击任意处开始」提示（呼吸动效）。

**动画**：

- 入场动画：logo 淡入、标题左滑入、副标题右滑入、hint 淡入（错峰 BeginTime）。
- hint 呼吸：Opacity 0.3↔0.7 循环。
- 渐出动画：点击后走**墨滴化开**（动效总控开启时的主路径，见 7.1）；动效关闭或化开失败时退回 Overlay 线性淡出 400ms 兜底。随后停呼吸动画 → 进入主内容 → 导航栏渐入。

**响应式**：`UpdateWelcomeLayout` 根据窗口高度缩放各元素尺寸 + 用 Transform 定位（`WelcomeLogoTransform.Y = -0.2875 * h` 等）。

**展示逻辑**：

- `WelcomeOnLaunch = true`：每次双击启动都展示。
- `WelcomeOnLaunch = false` + `HasCompletedWelcome = true`：跳过欢迎页直接进主内容。
- 点击欢迎页后写 `HasCompletedWelcome = true` 并同步落盘。

### 7.1 欢迎页退场：沙堡击碎（墨滴与纯淡出为兜底）

点击欢迎页任意位置：品牌标碎成 **100,072 颗真彩色沙粒**（每颗取自 logo 像素；1024² 原图按 389×389 采样、alpha ≥ 120）。起爆按 logo 的实时矩形与点击位置为每颗沙粒给出径向外抛速度（300–940 DIP/s，叠加点击方向偏置），施以微重力（210）与阻力（1.25/s），在 1.4s 生命期的最后 0.7s 渐隐。引擎在欢迎页展示期暖机（像素、画布与首帧），沙粒飞出窗口 160 DIP 后剔除，帧距写入 `perf.log`。620ms 换幕时主内容在沙下显形；轮播只在沙尽后经低优先级派发出现。沙堡不可用时退回墨滴路径（`PaintMeltBlob` / `SpreadBlob`）；动效关闭时走 400ms 线性淡出兜底。

### 7.2 首启向导（全屏八页 + 墨滴终章，含 Novara Space 页）

- **触发**：`HasCompletedCarousel = false` 时首启全屏展示；完成或「跳过」后置位，不再弹。
- **八页**：入口（一切从右键菜单开始）→ 顶部四标签（备忘 / 路径 / 计划 / 记录四简介）→ 快捷呼出（边缘把手 + 搜索 / 捕获 / 锁定三热键）→ 隐私锁与 Windows Hello → **Novara Space**（封存、时间胶囊与什么留在外面）→ MCP 接口 → 互联（快照与同步）→ 终章（「开始使用」）。点「跳过」到末页，而不是直接退出向导。
- **页间切换**：水平位移滑出滑入（300ms Accelerate；旧页 210ms 淡出，新页 30ms 延迟 200ms 淡入）。
- **墨滴终章**：末页点「开始使用」→ 三墨滴从按钮位置起爆扩散（与墨滴兜底同参数）；`CompositionBackdropBlur` 把向导层模糊化尽（BlurAmount 6→0），主内容交叉淡入；完成后 `HasCompletedCarousel = true`。
- **固定播放**：向导终章**不受动效总控 gating**；欢迎页沙堡受总控（关闭走兜底）。

---

## 8. 备忘页（BasicMemoPage）

标签页 1，管理备忘分组与条目。

### 8.1 功能

- 分组管理 + 条目管理 + 搜索 + 弹窗编辑 + API 连通检测。
- 分组 / 条目星标置顶角标（仅对应卡片）；置顶卡排最前。
- 双击条目复制敏感字段。
- 分组删除：组内条目救援为独立条目（GroupId=null）。
- 未分类卡永远置底，分组卡绝不出现在它下面。

### 8.2 条目类型与字段

| 类型 | 必填字段 | 其他字段 |
|------|---------|---------|
| 邮箱 | 地址 | 密码 / 备注 |
| 账户 | 账号 | 密码 / 网址 / 备注 |
| API Key | 名称 | Key / URL / 备注 |
| 网站 | 网址 | 账号 / 密码 / 备注 |
| 银行卡 | 卡号 | 持卡人 / 有效期 / CVV / 密码 / 备注 |
| WiFi | 网络名 | 密码 / 备注 |
| 证件 | 证件号 | 姓名 / 签发机构 / 有效期 / 备注 |
| 自定义 | 名称 | 自由字段 |

- 表单槽位 `FormField2~7`（7 行）。
- 编辑回显按**字段标签映射**（`FieldSlotFor(type, label)`）而非位置，兼容旧数据。
- 自定义类型未主动选图标时**随机分配**一个 Group 图标（不复用旧拼图默认）。
- 敏感字段 `CanCopy = true`（卡号 / CVV / 密码 / 网络名 / 证件号 / 账号 / 网址等）。

### 8.3 核心数据结构

- `_groupIds` / `_entryIds`：Border → Guid 映射（内存 key 稳定，持久化用 GUID）。
- `_starredCards` / `_pinnedGroupCard` / `_pinnedEntryCards`（HashSet）：星标 / 置顶状态。置顶为区域化模型：条目置顶位于自己所在区域的栈顶（所在分组的条目栈或未分类栈，经 `RegionPinnedEntryCard(container)` 查询），永不越区；分组置顶全局唯一，携整组升至列表最上方。
- `_standaloneEntries` / `_entriesInGroup`：未分类条目 / 组内条目列表。
- `_targetGroupCard` / `_pendingMoveEntry` / `_editingEntryCard`：弹窗操作标记（Hide 完成 + Unloaded 双重清理）。

### 8.4 交互规则

- 弹窗打开：透明 Scrim 点击空白关闭；弹窗内点击不关闭。
- API Key 卡片：第二行显示 URL；卡上带「检测」按钮（三档连通检测 + 历史），左侧另有「模型管理」按钮（官方模型按需拉取、一级只读 + 二/三级单选、星标替代删除、自定义 ID 保留逃生口）。
- 移入 / 移出：`MenuFlyoutSubItem` 二级子菜单（分组图标 + 未分类）。
- 拖拽排序：幽灵副本跟手，真卡片不动（稳定版，详见 10.5）。
- 新条目落位：置顶之后、未分类卡之前（组内插最前）。

---

## 9. 程序与脚本启动器页（FilePathPage）

标签页 2，程序与脚本启动器（原路径备份）：卡面左侧只有名称与单行路径，右侧只有一个启动按钮。

### 9.1 功能

- 卡片：名称 / 单行路径两行（不再显示属性行与备注行）；右侧单一启动按钮（圆圈+三角，品牌蓝，失效红），悬停整圆放大 1.3；全程序无视觉焦点圈（自定义控件已抑制系统焦点视觉；键盘可用性不变，仅去掉视觉指示）。
- 可运行标识：不新增图标，启动文件类卡（EXE/MSI/MSIX/APPX/COM/SCR/CPL/MSC/JAR、BAT/CMD/PS1/VBS/VBE/JS/JSE/WSF/WSH/SH/PY/PYW/AHK/AU3、LNK/URL）的分隔线为金色 `#FFD700`，普通路径为中性灰；文件夹回灰；失效的可运行卡保留金色（红框与红启动键表达失效）。
- 启动语义：启动键按「始终管理员」与「始终使用参数」生成；右键「以管理员身份运行」「带参数运行」（无保存参数时隐藏，继承始终管理员）；工作目录失效回退文件目录并提示；`.lnk` 不覆盖快捷方式工作目录。
- 配置弹窗：只读属性（类型 / 完整路径 / 大小 / 文件数 / 创建·修改 / 最近探测）+ 启动参数 +「始终使用该启动参数」（参数为空时置灰并保持未勾选，首次输入自动勾选一次）+ 起始目录（浏览 / 清空，空 = 文件所在目录）+「始终以管理员身份运行」；文件夹隐藏启动三块。
- 路径有效性检测：有效 = 品牌色（深浅主题 `#7276FF`，类纸主题随款）/ 失效 = 主题危险红 `AppDangerTextBrush`；检测五触发：创建 / 编辑、30 分钟定时、启动、空白区全量、单卡右键。
- 复制路径 Toast；打开所在位置 `explorer /select`；无效卡启动 / 打开只提示不真开。
- 置顶单卡首位；拖拽排序。

### 9.2 核心实现

- `FilePathLaunchPlan` / `FilePathLauncher`（Novara.Core）：启动语义表与 `ProcessStartInfo` 构建（管理员 `runas`、错误分类）。
- `FilePathRunnable`：扩展名 → 可运行布尔（大小写不敏感，25 类）。
- `_launchButtons` / `_launchIconShapes` / `_cardDividers`：单启动钮、圆圈+三角画刷、分隔线引用。
- `_autoCheckTimer`：30 分钟 DispatcherTimer 全量检测。
- `_cardBaseBorderColor`：卡片基准边框色（hover 恢复用）；卡片 hover：仅该卡边框变色 + 上移（独立画刷副本）。
- 拖拽排序：幽灵副本（同计划页稳定版）。

---

## 10. 计划页（PlanPage）

标签页 3，待办 + 便签卡片。

### 10.1 待办卡片

**卡片结构**：标题行（图标 + 标题 + 置顶 + 星标 + 完成徽标 + 展开按钮）+ 主体（主待办行 + 子待办行）。

**勾选联动**（联动触发点唯一：子待办勾选状态变化）：

- 子全勾 → 主自动勾 + 折叠。
- 子全勾后取消任意子 → 主同步取消 + 强制展开。
- 手动取消主 → 不回写子（P5）。
- 完成判定 = 全部条目均勾选。

**折叠规则**：

- 存在未勾选条目 → 强制展开。
- 全部勾选完成 → 默认折叠；手动可展开。
- 无子待办的卡片：不显示展开按钮，勾选即完成即折叠。

**完成徽标**（三色）：全部勾选完成时，标题行显示三色「完成」徽标（浅品牌蓝 `#8C93FF` 旗帜 + 品牌蓝 `#7276FF` 旗帜 + 白色对勾，3 个 Path 原始坐标叠放 + Viewbox 缩放）。

**编辑重建迁移**：创建时间原样保留；星标 / 置顶保留；勾选按逐条内容对比继承（主文本变只重置主、子项变只重置该行、新增默认未勾选）。

### 10.2 便签卡片

- 内容超长（>240 字）或含换行 → 展开按钮；展开状态 `IsExpanded` 持久化。
- 右键菜单顺序：星标 → 置顶 → 发送/取消桌面 → 编辑 → 分隔 → 删除。

### 10.3 时间提醒

待办 / 便签卡右键「设置提醒」→ 卡片边框渐变（品牌蓝 → 提醒暗红，RGB 线性插值；起点 `PaperTheme.BrandColor` 随类纸款，终点浅色 `#8F3B3B` / 深色 `#A04343`，进度 = 已过时间 / 总时长）；**边框粗细随同一进度连续插值（从 1px 起，与路径页卡片一致，渐变到 3px；Thickness 为原生 double，无阶梯跳变）** + 系统级提醒 + Toast + 桌面提醒卡（详见 19）。

### 10.4 筛选与排序

- 筛选：混合 / 待办 / 便签（按 Visibility 真过滤，筛选视图禁用拖拽）。
- 拖拽排序：`Order` 字段落盘。
- 新卡片落位：非置顶区最前（`AssignNewCardOrder`）。

### 10.5 卡片拖拽排序（四页复用稳定版）

- 真卡留在列表不动（边框品牌蓝 + Opacity 0.35）。
- 跟手的是幽灵副本（RenderTargetBitmap 截图 Image，覆盖层 Canvas IsHitTestVisible=False）。
- 拖拽动画手动逐帧插值（async Task.Delay），禁用 Storyboard。
- 自动滚动用 `CompositionTarget.Rendering`。
- 落点约束：置顶卡不可拖；原位重置 `_dropIndex`。

---

## 11. 记录页与编辑器（DiaryPage / DiaryEditorPage）

标签页 4（「记录」），承载「HTML 富文本日记」+「Markdown 文档」双格式。

### 11.1 列表页（DiaryPage）

- 排序：置顶优先 + 修改时间倒序。
- 星标 / 置顶切换增量更新（不重建列表）。
- MD 文档卡片加金色「文档」徽标（16px），HTML 日记加「日记」徽标。
- 筛选：混合 / 日记 / 文档（融入「记录」标签箭头，真过滤，筛选视图禁用拖拽）。
- 新建入口：空白右键 → 新建文档 / 新建日记 / 导入文档。
- 导出：右键「导出▸」子菜单，HTML 日记为「导出 MD（含图）/（无图）」，MD 文档「导出 Markdown（原文）」。

### 11.2 编辑器（DiaryEditorPage）

**编辑器分流**（都是 WebView2 承载）：

- `format=html` → WebView2 + Tiptap 富文本编辑器（一字不动）。
- `format=markdown` → WebView2 + markdown-it 渲染（`html:false` 防 XSS），Write / Split / Preview 三种视图（两个独立切换钮，见下方「MD 视图三态」）。

**HTML 富文本工具栏**（11 按钮）：撤销 / 重做 / 加粗 / 斜体 / 下划线 / 文字颜色 / 对齐 / 代码块 / 水平分隔线 / 插入图片 / 收起（胶囊悬浮工具栏）。

**MD 工具栏**（17 按钮：16 命令 + 收起）：撤销 / 重做 / 加粗 / 斜体 / 删除线 / 行内代码 / 标题（单钮 + 弹层选择器，含 H1–H4）/ 无序列表 / 有序列表 / 引用 / 链接 / 图片 / 代码块 / 水平分隔线 / 表格 / 清除格式 / 收起。

**MD 视图三态（Write / Split / Preview）**：`MdViewMode` 枚举 + `SetMdView` 唯一状态机入口（按钮亮灭、JS 派发、工具栏联动、换文档复位全集中于此，禁止散写分支）。入口 = 预览钮点击进**等分分屏**；「灭灯」语义：分屏态点代码钮 → 灯灭进纯预览、点预览钮 → 灯灭进纯代码，纯态点灭的钮 → 回分屏。贯穿分割线可拖**连续 0~100%**（CSS grid `--split` 变量 + 6px divider），拖至极值自动回纯态（C# 纯态函数判定）。**分屏布局**：grid 单行三列（`minmax(0,1fr)` 行），**标题移入源码列顶部、随源码滚动滚走**（预览列不显示标题），水平分隔线废除（写态保留），滚动区占满窗口全高；`#md-split-col` 为源码列滚动容器（含 title+sep+ta，滚动条隐藏，尾部 80px 垫），ta 不自滚（`overflow:hidden`，高度交 `autoResize` 的 split 分支设为内容高），预览列尾部同样留出 80px，滚到最底时末尾不会被悬浮工具栏遮挡；**分屏态标题可编辑**（修改经 `autoResize` 刷新列滚动范围）。**行级跟随**（纯模板层实现，textarea 唯一数据源）：按空行分块渲染、每块携带源起始行号；隐藏镜像 div 逐源行测量行高；对齐公式把两列的同一行钉在同一水平线（源码侧换算含标题块高度常数 `titleH`），编辑行在视口带内纹丝不动、视野外才平滑滚回；编辑以 150ms debounce 以编辑块为锚重渲染；`autoResize` 的 height 坍缩-恢复周期保存/恢复列滚动位（防输入跳底）。工具栏按钮/撤销重做经 `setRangeText`/`execCommand` 改值（不触发 input 事件），统一以 `syncAfterEdit()` 立即刷新高度、镜像与预览。左列隐藏滚动条、右列品牌滚动条、长行与表格自动折行适配列宽。HTML 富文本编辑器不参与（一字不动）。

**安全**：

- HTML 保存 / 加载**双净化**（`HtmlSanitizer` 白名单：b/strong/i/em/u/s/span/font/div/br/p/img/ul/ol/li/a/pre/code/hr/blockquote/h1-h6；移除全部 `on*` 事件属性含实体编码变体、`javascript:` / `vbscript:` / 非图片 `data:` 协议）。
- 标题用 textContent 纯文本渲染（防元素化/脚本）；上限 120 字符（去空白，JS keydown/paste 拦截 + C# 兜底）。
- 单篇图片总大小上限 20MB（base64 内嵌存储膨胀防线）。

**保存守卫**：

- `_webViewReady=false` 禁止保存（防内容覆写）。
- JS 执行失败返回 null 放弃保存（防空白覆盖）。
- 退出时保存编辑器脏内容（Closing 先 Cancel 后异步保存再放行）。
- 脏检查：标题 / 正文快照对比，未变则不保存 / 不弹「已修改」。

---

## 12. 设置页与工具页（SettingsPage / ToolsPage）

设置面分为两个卡片式页面：设置页（偏好项）与工具页（数据 / 互联 / 维护）。

**设置页卡片**：

| 卡片 | 功能 |
|------|------|
| 显示模式（主题） | 浅色 / 深色 / 跟随系统（存储 + 重启闭环） |
| 语言 | 五语言切换（存储 + 重启闭环） |
| 自定义选项卡 | 勾选 / 取消四标签页显示（至少保留 1 个） |
| 开机自启 | 注册表 HKCU Run 键（显示真实状态） |
| 全局右键菜单 | 桌面 / 文件右键菜单开关 |
| 窗口退出行为 | 直接退出 / 托盘驻留 |
| 隐私访问锁 | 设密 / 改密 / 关锁 / 警告四弹窗 |
| 自动锁定 | 空闲计时（5 / 10 / 30 / 60 分钟 / 从不）+ Windows 锁屏联动 + 立即锁定热键 |
| 快速捕获 | 全局热键（Ctrl+Shift+N）+ 启用开关 |
| 动效 | 动效开关（确认弹窗 + 保存 + 重启） |
| 边缘菜单 | 边缘菜单停靠边侧 |
| 欢迎页展示 | 每次启动都展示欢迎页 |
| 检查更新 | 用户点击触发的更新检查（比对 `latest.json` 清单） |
| Novara 官网 | 打开 novara.xin |

**工具页卡片**：

| 卡片 | 功能 |
|------|------|
| 数据概览 | 条目 / 分组 / 待办完成率 / 存储占用 + 数据库健康指标（加密状态 / 最近备份 / 快照份数 / 完整性 / 孤儿引用）（默认关，开启后默认展开） |
| MCP 接口 | 总开关 + 逐客户端权限矩阵 + 审计日志查看 + 配置（详见 16） |
| 互联同步 | 跨设备配对 / 立即同步 / 设备中心 / 本地同步审计（详见 17.2） |
| 安全快照 | 导出加密自包含 HTML 查看器（详见 17.1） |
| 工作空间 | 管理工作空间 |
| 网络活动 | 本地活动流水；发起 API 检测调用时显示目标端点 |
| 数据备份 | 快照 / 恢复 / 自动备份 / 加密 `.novaenc` 导出与导入 |
| 数据归档与还原 | 导入 / 导出（原生 / CSV / MD / HTML / PDF） |
| 资料库重置 | 高危确认 → 删三文件重建 |

**隐私锁四弹窗**：

- A 设密：6 位两次一致 → 写 security.dat → 内存全量加密即时写盘。
- B 改密：验证原密码 → **改密事务**（先 Reencrypt 再切 security.dat）。
- C 关锁：解密为明文写盘 → 删 security.dat。
- D 警告：红色文案 + 红色三态确认键。

**导入导出**：明文导出带 SHA-256 完整性头（双头探测兼容旧 MD5 头文件）；加密 `.novaenc` 导出使用独立备份密码。有锁时均需密码验证；导入不覆盖 security.dat / lockout.dat；导入后 ReloadPages + 语言/主题变化提示重启生效。

---

## 13. 全局搜索（SearchPage）

全局搜索（Ctrl+K）覆盖备忘 / 路径 / 待办 / 便签 / 日记五类实体。

### 13.1 索引化

打开搜索页时一次性预构建索引（`RebuildIndex`，所有非软删实体的可搜文本小写），后续每次回车只遍历索引匹配，不再现场拼接字符串。

### 13.2 模糊搜索

- query 按空格分词，所有词 AND 命中（`MatchesQuery`）。
- 词内先精确子串，再**子序列模糊**（`ContainsFuzzy`，`memo` 命中 `memorandum`，中文按字匹配）。

### 13.3 排序与渲染

- 相关性排序：标题命中优先，同组时间倒序。
- 分批渲染：`ChunkedRender` 分帧（每批 8 张），避免一次性 reparent + 动画卡顿。
- 来源标签：卡片右上角品牌色小标签（备忘 / 路径 / 计划 / 日记 / 文档）。
- 来源筛选：混合 / 备忘 / 文件 / 计划 / 日记 / 文档。
- 点击结果跳转 + 目标卡闪烁（缩放脉动 + 边框品牌色闪 + 恢复原色）。

### 13.4 命令面板

输入 `>` 作为首字符后，同一输入框切换为命令模式：新建备忘 / 待办 / 便签 / 日记 / 文档、打开回收站或设置、立即锁定。命令复用结果卡渲染（图标 + 文案），支持键盘导航，无匹配时回落到搜索空态。

---

## 14. 回收站（TrashPage）

- 五类实体加 `IsDeleted / DeletedAt` 软删。
- TrashPage 独立整页：混合排序（按删除时间）/ 恢复 / 永久删除 / 清空。
- 每行卡片右侧「恢复」（品牌蓝边框）/「永久删除」（红边框）两按钮。
- 7 天启动自动清理过期软删（`TrashPage.CleanupExpired`）。
- 分组不进回收站（物理删，条目先救援到未分类）。
- 恢复 / 导出均不包含软删数据。
- 恢复清除星标 / 置顶状态（不继承关系）。

---

## 15. 桌面便签（StickNoteHost）

### 15.1 架构

`StickNoteHost.exe` 是**独立常驻进程**（无主窗口、托盘常驻）。主程序只负责写 `stickies.json` + 唤起 Host。

```
stickies.json（数据目录，避开 data.novadb 独占锁）:
{
  theme, language,
  notes: [{ id, kind, title, content, dueTime, items }]
}
```

- `id` = 数据库 `NoteCard.Id`。
- `kind` = note（便签）/ todo（待办）/ reminder（提醒）。
- `items` = 待办子项（`StickyTodoItem{ label, checked }`，`kind=todo` 时携带，双向同步）。

### 15.2 同步机制

- **主程序 → Host**：增删改 → 写 `stickies.json` → Host `FileSystemWatcher` 监听（回调在工作线程，必须捕获 UI 线程 DispatcherQueue）→ 刷新窗口。
- **内容驱动生命周期**：json 有卡 → 自启弹卡；全空 → 自退。
- **Host → 主程序**（反向）：待办勾选写回 `stickies.json`（300ms 去抖），主程序 watcher 同步更新卡片。

### 15.3 便签交互

- 整卡拖动 + 边缘 8px 缩放（纯 XAML 指针事件 + `SetWindowPos`，**禁用系统拖动循环**：合成器吞消息）。
- 锁定置顶（TOPMOST，Activated 里 SetWindowPos 刷新加固）。
- 纯色块无边框（`WM_NCCALCSIZE` 满铺根除客户区白边 + DWM 系统圆角 + DWM 边框色 NONE）；Alt+Tab 不可见（`TOOLWINDOW`）。
- 主题 / 语言跟随：`stickies.json.theme/language` 快照 + watcher，Host 永不因主题重启；**卡片颜色与尺寸持久化**（`stickies.json` 的 `Color` / `W` / `H`，主程序与 Host 双侧模型副本锁步）。
- 编辑跳转 IPC：Host 右键「编辑」→ 写 pending-edit.json + 命名事件 `Local\Novara.EditRequest(.Dev)` → 主程序切计划页打开编辑弹窗（未运行则自动启动，冷启动重试 ~4s）。

### 15.4 提醒卡

`kind=reminder + dueTime`；300×180 右下角出现向左堆叠；倒计时红字每秒跳动；到期 `MessageBeep×3` + Toast + 手动脉冲变红 → 自动关闭删数据。

### 15.5 卡片视觉

- **纯色块，无描边**（DWM 边框色 NONE）：背景 / 文字取自所选**色板对**（bg + 0xDD 前景，内部细边框用 0x55 前景）。
- **24 色自包含色板**（类纸 theme 4 + 纸色 paper 10 + 纯色 pure 10；每对 bg+fg 自包含配色、不随主程序主题）；右键「颜色」子菜单选择；提醒卡不走色板。
- 标题恒品牌蓝 `#7276FF`（保留品牌元素）。
- 待办卡复选框：选中经典品牌蓝 + 白勾，未选中圆角淡边框。

---

## 16. MCP Agent 接口

Novara 提供本地 MCP 服务，让任何 MCP 客户端（AI Agent）原生发现并调用工具，读写 Novara 数据。

### 16.1 架构

```
MCP 客户端 (stdio)
    ↓ JSON-RPC
NovaraMCP.exe（纯转发 stdio 前端，手写 JSON-RPC：initialize / tools/list / tools/call / ping）
    ↓ 命名管道 Novara.Mcp
主进程 McpService（未解锁门控 → token 鉴权 → 进程授权 → 权限矩阵 → 脱敏 → CRUD）
```

### 16.2 工具清单（16 个）

| 类别 | 工具 |
|------|------|
| 创建 | create_memo / create_todo / create_note / create_diary / create_path |
| 更新 | update_memo / update_todo / update_note / update_diary / update_path |
| 查询 | list_items / read_item / search_items / get_auth_status（零权限自查） |
| 删除 / 恢复 | delete_item（软删；需客户端删除位 **且** 全局总闸） / restore_item（需客户端更新位） |

### 16.3 安全模型

- **隐私锁门控**：库未解锁时一律拒绝。
- **token 鉴权**：总开关默认关，开启自动生成 token（Base64Url 32B）。
- **逐客户端授权 + 权限矩阵**：首次连接弹窗确认；批准后每个客户端持有独立的 20 位权限矩阵（读 / 建 / 改 / 删 × 五类数据）。新客户端除备忘外默认只读；混合列举绝不泄露无权分区。
- **删除总闸**：全局总闸与客户端自身删除位取与。
- **审计日志**：每次调用（含被拒绝的尝试）落本地日志（进程 / 时间 / 工具 / 对象 / 结果），字段限长、凭据掩码；可在 MCP 卡片查看。
- **脱敏**：敏感字段（密码 / API Key）脱敏输出；`update` 不可篡改已有敏感字段、可新增敏感字段。
- **写边界**：`create` / `update` / `delete`（软删）/ `restore_item`（更新位）；回收站不暴露；`format` 不可改。Novara Space 完全不对 MCP 暴露，封存条目位于独立密码的加密存储中。

### 16.4 设置页 MCP 卡片

标题 + 折叠 / 审计记录 / 配置 / 总开关按钮 + 授权列表面板（空态居中提示、非空随内容，每行 = 进程 + 权限按钮 + 红色撤销）。批准客户端后自动进入其权限矩阵弹窗；另有四弹窗：配置（Key 重置 / JSON 复制）/ 重置确认 / JSON 选择（JSON / 提示词）/ 删除权限确认。

---

## 17. 互联时代：快照、同步与自托管

互联时代包含 Novara Snapshot、跨设备同步与自托管产品化。互联契约是密钥、信封与字段白名单的唯一来源。

### 17.1 Novara Snapshot
- 将勾选的数据分区导出为一个自包含、永远加密的 HTML 查看器，任何设备可读。
- 容器 = `.novaenc` v4（44 字节自描述头作为 AES-GCM 附加数据、PBKDF2-SHA256 3,000,000 次迭代、gzip 载荷），与加密备份完全同一份版本化契约。
- 每次导出都必须输入密码（隐私锁密码或独立密码），且恒产出加密容器，与本机库自身是否加密无关。
- 源码：`SnapshotViewer/`，即 `index.html` 模板 + `viewer.js` / `viewer.css` 单一来源，导出时内联回自包含单文件；`decryptSnapshot` / `render` 稳定契约；TOTP 在浏览器本地实时计算。

### 17.2 跨设备同步
- 引擎（`Novara.Core/Services/Sync*.cs`）：`SyncEngine`（一轮编排）、`SyncPlanner`（纯决策：NoOp / Push / Pull / Conflict / WaitUnlocked / RestorePending / RollbackRejected）、`SyncApiClient`、`SyncPayloadApplier`（经已发布的 `ImportBackup` 链路落地远端载荷，本机设置保留）、`SyncStateStore`。
- 服务端：`Novara.Sync.Server`（逻辑：`SqliteSpaceStore` / `FileSpaceStore`、`TokenAuth`、`RetentionPolicy`）+ `Novara.Server`（宿主，`AssemblyName=NovaraSync`；REST 端点与 `space` 命令行）。契约上只经手密文：`If-Match` 乐观并发、被覆盖版本保留为冲突副本、永不解密。
- 网页阅读器/编辑器：`Novara.Web/` 托管于 `/web`；令牌与口令只在内存，零持久化。
- PC 侧接线：`Services/SyncService.cs`（会话、定时器、配对）+ 设备中心 + 本地同步审计（`SyncAuditLog`）。

### 17.3 自托管与检查更新
- 官方 Docker 镜像（多阶段、非 root、`/data` 卷、HEALTHCHECK），配 `deploy/compose/` 与参数化的 `deploy/Caddyfile` 实现自动 HTTPS。
- 服务端工程面向 **net10.0**；桌面端与 `Novara.Core` 同样面向 net10.0（`Novara.Core` 是唯一共享层）。
- 运维命令行：`NovaraSync space create|list|show|delete|rotate-secret`（支持 `--json`，退出码 0 / 1 / 2）。
- 应用内检查更新：手动检查 + 可选的自动检查（默认关闭；应用运行期间最多每 6 小时一次）。拉取 novara.xin 上的静态 `latest.json` 清单，先验清单的 ECDSA 签名、再校验 SHA-256，之后才安装。

### 17.4 同步什么、什么永不离开
- `SyncFieldPolicy.CloneForSync` 白名单：五大数据分区 + 工作区 + 语言/主题；MCP 凭证、本机行为与一次性标记永不同步。

---

## 18. 主题与国际化

### 18.1 主题

- 主题档位：**跟随系统 / 深色 / 浅色**，另有**「类纸」档**四款纸色：**Cream（米黄）/ Almond（淡杏）/ Kraft（牛皮）/ Newsprint（冷灰）**；全新安装默认淡杏。
- 类纸实现：锁定浅色布局 + 启动时把 Paper 色表改写进内存 Light 槽（`Themes/PaperTheme.cs`，`App.xaml` 原值零改动）。存储字面量为中文「类纸 · 〈款名〉」（属既有中文字面量存储族）；读到未知字面量的旧版本按 switch default 安全降级为跟随系统。明文 `paper.dat` 提示让锁屏在解锁前即可取纸色。同一实现可扩展 N 款（色表 = 数据）。
- 档位切换一律走「存储 + 重启」闭环（**不做运行时热切换**）。
- `AnimationsEnabled`（动效开关）与 `EdgeMenuSide`（停靠边侧）为**本机偏好**字段，永不进入同步白名单；动效开关走「确认弹窗 + 保存 + 重启」闭环。
- 动态取色必须走 `App.GetBrush(key)`（按程序主题手动选字典），禁止直接索引 `Application.Current.Resources`，禁止缓存 Brush 引用。
- 品牌色统一 `#7276FF`（`AppPrimaryButtonBrush` / `AppAccentBrush` / `AppDialogBorderBrush` 三主题字典同值）。
- 按钮三级体系：主操作蓝（`#7276FF` → hover `#8C93FF` → pressed `#5855FF`）、次操作描边、危险红（`#CCFF4545` → `#FFFF4545` → `#CC3A3A`）。
- 弹窗按钮只三种：取消（描边）/ 确认蓝 / 确认红。
- 跟随系统实时联动：`UISettings.ColorValuesChanged` + 500ms 去抖 + UiQueue 封送。

### 18.2 国际化（i18n）

- **C# 静态字典 `AppResources.cs`**（5 语言 5 本字典，Key 全对齐）。
- `x:Bind` 静态方法绑定；MainWindow（不支持 x:Bind）用中文原文 + `Tag="Key"` 运行时 ApplyLocalizedTexts。
- 切换闭环：设置页语言下拉 → 落盘 → 弹窗确认 → 重启生效（**不做热切换**）。
- 异常兑底：配置损坏 → 系统语言 → 中文；Key 缺失 → 返回 key 占位不崩溃。
- 跟随系统：`AppLanguage` 空 = 跟随系统，读 `GlobalizationPreferences.Languages[0]` 映射（zh-Hant/TW/HK/MO→zh-TW、zh-*→zh-CN、en→en-US、ko→ko-KR、ja→ja-JP、其他→en-US 兜底）。
- 英文布局约束：自动宽度适配、禁固定硬宽、长文 TextWrapping。

---

## 19. 提醒系统

三层提醒：

| 层 | 机制 |
|----|------|
| 应用内 | 待办 / 便签卡右键「设置提醒」，卡片边框渐变（品牌蓝 `PaperTheme.BrandColor` → 提醒暗红：浅色 `#8F3B3B` / 深色 `#A04343`，RGB 连续插值），到期弹窗 |
| 系统级 | `ReminderScheduler` 用 `schtasks` 注册一次性任务（`/sd` 日期 `yyyy/MM/dd`），到点拉起 `Novara.exe --reminder <id>` |
| Toast | `ToastService` 发 `AppNotification`（带系统音效），unpackaged 前置 AUMID 快捷方式 |

数据：`TodoCard` / `NoteCard` 加 `ReminderAt`（截止时间）+ `ReminderSetAt`（设置时刻）。

- 边框渐变：进度 `p = (Now - ReminderSetAt) / (ReminderAt - ReminderSetAt)` 夹 0~1，品牌蓝 → 提醒暗红 RGB 连续插值（端点同 §10.3）。
- 到期弹窗：卡片内容 + 「知道了」，只弹一次；点击清字段 + 删任务 + 复原。
- 运行中提醒经单实例 Mutex + `ReminderDueRequest`（pending json + 命名事件）转发；未运行则启动并解析参数弹提醒。
- 到期已过才开机 → 静默丢弃（设计如此）。
- 桌面提醒卡也接入 Toast + `MessageBeep×3` + 到期自动关闭删数据。

---

## 20. 导入与导出

| 格式 | 用途 | 说明 |
|------|------|------|
| 原生备份（.novabak） | 完整备份 / 恢复 | 明文，带 SHA-256 完整性头（兼容旧 MD5 头文件）；有锁需密码验证；导入校验 + 回滚 + Id 去重 |
| CSV | 备忘导入 / 导出 | 兼容 KeePass / Bitwarden 三种方言，自动识别 |
| Markdown | 汇总 / 单篇 / 文档原文 | 只读不可导入 |
| HTML 合集 | 记录页合集 | 品牌 logo + 官网 + 宣传语 + 打印友好 CSS |
| PDF 合集 | 记录页合集 | 离屏 WebView2 `PrintToPdfAsync` 静默转 PDF（A4） |

- 导出恒明文；有锁时均需密码验证。
- 导入不覆盖 `security.dat` / `lockout.dat`。
- 隐私锁改密 / 关锁 / 忘记密码 / 重置 / 导入 / 损坏重建均同步增删 Windows Hello 凭据。
- CSV 导出流程：二次确认弹窗 → FileSavePicker(.csv) → UTF-8 BOM 写出。
- CSV 导入流程：FileOpenPicker(.csv) → 自动识别方言 → 预览弹窗 → 导入（全部扔未分类，不自动建组）。

---

## 21. API 三入口检测

备忘页 API Key 条目经卡上「检测」按钮提供三档检测（菜单项，不再是旧版单一右键动作）。核心逻辑全在 `Novara.Core/Services/`（纯逻辑、可单测）：`ApiProbeService`（入口一，原有）/ `ApiChatClient`（共享聊天客户端）/ `ApiDiagnoseService`（入口二）/ `RelayProbeService`（入口三）/ `ProbeDataSetLoader`（探针数据集）。

| 入口 | 服务 | 消耗 | 定位 |
|------|------|------|------|
| 接口连通检测 | ApiProbeService（原有） | 0 | 连通性 / 密钥校验 |
| 接口状态诊断 | ApiDiagnoseService | 1~3 请求 | 可达性 + 有无余额（推断）+ 元数据 + 延迟/TTFT |
| 中转站探针检测 | RelayProbeService | 十余请求 | 8 探针 + 加权评分 + 四级判定 |

- **厂商识别**：按 URL host 关键字分派模板（OpenAI / OpenRouter / Anthropic / Gemini / Azure / Groq / Together / Perplexity / 智谱 / 通义 / DeepSeek / Moonshot / Mistral / SiliconFlow / StepFun / 小米 MiMo / Ollama + generic 兜底）。
- **鉴权方式**：bearer / x-api-key / api-key / query / raw；小米 MiMo 用 `api-key` 头而非标准 Bearer；generic 回退链 Bearer → 裸 key × 多端点。
- **状态 9 态**：成功 / 密钥错 / 无额度 / 限流 / 无接口 / 权限 / 服务端错 / 网络错 / 未知。

### 入口二：接口状态诊断
- 可达性门 + 余额推断（错误码 + message 关键词 `insufficient/quota/billing/balance/credit/欠费/余额/额度`）+ 元数据 + 延迟/TTFT（强制 stream）。
- chat 端点推导（禁止硬编码 `/v1`）：models 端点父目录 + `/chat/completions`，各厂商前缀不同（智谱 `/api/paas/v4`、通义 `/compatible-mode/v1`、Groq `/openai/v1`；Ollama 与 Azure OpenAI 特殊处理）。

### 入口三：中转站探针（8 探针 + 评分）
- 8 探针：身份（响应元数据 `model` 字段，禁止问「你是谁」）/ 能力基准（题集）/ 格式遵从 / token 计费 / 工具调用 / 隐藏注入 / 响应投毒 / 长上下文截断。
- 加权评分（身份 0.20 / 能力 0.20 / 工具 0.15 / 计费 0.15 / 注入 0.10 / 投毒 0.10 / 格式 0.05 / 截断 0.05），skipped 剔除后重新归一化；四级结论：可信 ≥90 / 基本可信 ≥75 / 疑似 ≥50 / 高风险 <50。
- 抗作弊：随机 nonce、token 预算 2000（只算输出 token）、90s 全局超时、单探针容错、URL 白名单（防 SSRF）、小模型识别（能力/工具 FAIL 降 WARN）。
- 数据文件化：探针题集 + 投毒正则放 `ProbeDataSet.json`，替换后重启生效（不做热重载），内置兜底。

### 安全与日志
- `AllowAutoRedirect=false` 防 key 跨域泄漏；key 掩码 + 错误体脱敏；`ConnectTimeout=5s`。
- 诊断日志：`ApiChatClient` 每次 chat 落盘 `%LocalAppData%\Novara\relay-probe.log`（时间戳 / URL / 状态 / usage / 响应体截断）。

---

## 22. 窗口、托盘与单实例

- 默认「直接退出」，托盘驻留可选（设置页下拉）。
- `AppWindow.Closing` 拦截：驻留 → Cancel + Hide；直接退出 → 保存编辑器脏内容 + SaveSync 后放行。
- **单实例互斥**：命名 Mutex（`Local\Novara.SingleInstance(.Dev)`）+ FindWindow 按标题唤醒，第二实例静默退出；MCP 后台模式无窗口则发 `ShowWindowRequest` 唤醒信号。
- 右键菜单（桌面「打开 Novara」+ 文件 / 文件夹「添加到路径备份」）：HKCU\Software\Classes 用户级注册表键。
- 开机自启：HKCU Run 键（三重校验：值存在 + 展开环境变量 + exe 存在；路径带引号）。
- 设置页永久移除：变更存储路径 / 打开存储目录 / 资料库路径迁移（不暴露底层文件入口）。

---

## 23. 底层服务详解

### Novara.Core（纯逻辑）

- **NovaraStore**：`Load` / `LoadWithPassword` / `SaveAsync`（SemaphoreSlim 串行 + 快照合并 + 300ms 去抖）/ `SaveSync` / `EnableEncryption` / `DisableEncryption` / `Reencrypt`（失败回滚）/ `ExportBackup`（恒明文 + 软删过滤）/ `ImportBackup`（校验 + 回滚 + 归一化 + Id 去重）/ `ResetDatabase`；写盘 tmp+Move 原子替换 + Flush(true)。
- **CryptoService**：`Encrypt`（v1 CBC）/ `Decrypt` + `EncryptGcm` / `DecryptGcm`（v2/v3 GCM），以及 v5 自描述头（Argon2id 或 PBKDF2、SHA-256 完整性预检、AAD 绑定头部）；PBKDF2-SHA256 3,000,000 次迭代。另有 `ExportBackup`（明文）、`ExportBackupEncrypted`（`.novaenc` v4 容器）与 GZip 解压炸弹防护。
- **PasswordService**：`security.dat` 双盐 + 版本化密码哈希（V1 加盐 SHA256 → V2 PBKDF2-SHA256 3M）固定时间比较；`lockout.dat`（FailCount/Until/Enabled）；`SetBaseDir` 路径注入。
- **ApiProbeService**：入口一，厂商识别 + 协议矩阵 + 错误分类 + 脱敏（见 21）。
- **ApiChatClient**：共享聊天客户端（OpenAI/Anthropic/Gemini 三协议 + 流式 + usage/TTFT + chat 端点推导）。
- **ApiDiagnoseService**：入口二，可达性 + 余额推断 + 元数据 + 延迟（见 21）。
- **RelayProbeService**：入口三，8 探针 + 加权评分 + 四级判定 + 抗作弊（见 21）。
- **ProbeDataSetLoader**：探针数据集加载 + 校验 + 内置兜底。
- **McpLogic**：16 工具纯逻辑（token 鉴权 / 脱敏 / CRUD / 恢复 / 权限自查），可单测。
- **CsvImportExportService**：导出 + 解析（自动识别三种方言表头 + 按类型模板建字段）。
- **Loc**：i18n 注入委托。
- **CoreEnv**：数据目录名（Debug/Release 隔离）。

### Services（UI 相关）

- **StartupService**：注册表 HKCU Run 键的 Enable/Disable/IsEnabled（三重校验）。
- **StickySync**：`stickies.json` 读写（tmp+Move 原子 + 命名互斥锁）；`FindHostExe`（发布=同目录；开发=逐级上溯 bin）；主题 / 语言 / 发送到桌面 / 清空；反向通道 FileSystemWatcher。
- **ContextMenuService**：右键菜单注册（桌面 + 文件/文件夹）。
- **CrashLogger**：三源异常落盘（AppDomain/TaskScheduler/Application → logs\crash-*.txt，滚动 10 份 + 脱敏）。
- **AutoBackupService**：滚动快照 + 恢复 + 周期定时器（字节复制 data.novadb）。
- **McpService**：命名管道 + 鉴权 + 分发 + 未解锁门控。
- **WindowsHelloService**：PasswordVault 存取（resource="Novara"/userName="winhello"）+ UserConsentVerifier 验证。
- **ToastService**：AppNotification Toast（unpackaged 前置 AUMID + Register）。
- **ReminderScheduler**：schtasks 注册一次性任务。
- **ChunkedRender**：分批渲染辅助（DispatcherQueue 低优先级分帧）。
- **HtmlSanitizer**：XSS 白名单净化（从 DiaryEditorPage 提取，供 HTML 导出 / MCP format=html 复用）。
- **Motion**：令牌化动效层，含时长 / 缓动工厂 / 弹窗 Show-Hide Transform 通道 / stagger 接线，全程序动画唯一参数来源。
- **DialogDepth**：弹窗基础设施，含 ThemeShadow 挂接、压暗层（Veil）显隐、可选的模糊 / tint 景深处理。
- **GlobalHotkeyService**：全局热键，含快速捕获（Ctrl+Shift+N）与立即锁定（Ctrl+Shift+L）。
- **NetworkActivityService**：本地网络流水，API 检测等用户主动调用前后 Begin/End，驱动标题栏指示器。
- **CountdownBorder**：30 秒冷静期控件（硬删 / 清空 / 重置等危险确认）。
- **RelayCommand**：ICommand 最小实现（托盘命令绑定）。
- **EditRequest / AddPathRequest / ReminderEditRequest / ReminderDueRequest / ShowWindowRequest**：IPC 请求（pending json + 命名事件）。

---

## 24. 构建与发布

发布链路：

```
dotnet publish -r win-x64 --self-contained
  → 手动补 Novara.pri（缺它启动即 0xc000027b 闪退）
  → Inno Setup 编译 Installer\setup.iss
```

关键坑（务必遵守）：

- **发布目录必须先清空**：`dotnet publish -o` 只覆盖同名文件、从不删除残留。旧版本残留的 `Novara.pri` + 新 DLL 会造成编译期 XBF 资源错位，所有改过 XAML 的页面启动即崩（生成代码中 `InvalidCastException`）。
- **Novara.pri**：publish 产物不含 pri，必须从构建输出手动补齐并核验其与 DLL 同批次 mtime；缺它启动即 `0xc000027b`。平台强制 x64 后文件位于 `bin\x64\Release\...`。
- **StickNoteHost 以完整自包含包随发**：Host publish 到独立临时目录，然后把全部产物（exe + dll + deps.json + runtimeconfig + 原生库）复制进发布目录的 `Host\` 子目录。只带裸 `StickNoteHost.exe`（apphost）在全新机器上即死（事件 1023）。`resources.pri` 在 `Host\` 内无害，但发布目录根绝不能出现。
- **NovaraMCP 独立发布**：纯 net10.0 控制台，`PublishSingleFile=true` + `SelfContained=true`，publish 产单个自包含 exe（无 `resources.pri`）。只复制 `NovaraMCP.exe` 到主程序发布目录。
- **Win2D 核验**：确认发布目录含 `Microsoft.Graphics.Canvas.dll` 与 `Microsoft.Graphics.Canvas.Interop.dll`（模糊特效依赖）；缺失时静默降级不崩溃，但观感受损。
- 卸载器：删除自启注册表项 + 删 `data.novadb` 前先去 Hidden|ReadOnly 属性。
- 数据保留语义：卸载选「保留数据」则 `%LocalAppData%\Novara` 原样保留，重装自动恢复。
- 清 bin/obj 后首次编译先 `dotnet restore`（否则 NETSDK1004）。

---

## 25. 测试

`Novara.Tests`（xUnit）引用 `Novara.Core`，覆盖：

- 存储：零迁移契约（Format 字段）、加密 / 解密往返、损坏检测、导入回滚。
- 安全：密码哈希、锁定计数、改密事务。
- API 探测：厂商识别、协议矩阵、错误分类。
- MCP 逻辑：token 鉴权、CRUD、敏感字段脱敏。
- CSV：三种方言解析、字段映射。

纯逻辑层（`Novara.Core`）无 WinUI 依赖，保证可独立单测。

---

## 26. 目录结构

```
Novara/
├── App.xaml / .cs             入口：MainWindow 单例、GetString/GetBrush/CreateGeometry、单实例、UiQueue
├── MainWindow.xaml / .cs      主窗口：标题栏 + 4 页导航 + 欢迎页；托盘/重启/关闭退出；IPC handler
├── IconData.cs                全部 SVG 图标 path + GroupIconKeysInOrder 选择器顺序
├── AppResources.cs            5 语言静态字典（i18n）
├── Themes/
│   ├── DesignSystem.xaml      颜色/圆角/间距/字体（主题字典）
│   └── Controls.xaml          通用控件样式（按钮 / GlassMenuFlyout 等）
├── Novara.Core/
│   ├── Models/                MemoGroup / MemoEntry / EntryField / FilePathEntry / TodoCard /
│   │                          NoteCard / DiaryEntry / AppSettings / NovaraDatabase
│   └── Services/              NovaraStore / CryptoService / ApiProbeService / ApiChatClient /
│                              ApiDiagnoseService / RelayProbeService / ProbeDataSetLoader /
│                              PasswordService / McpLogic / CsvImportExportService / Loc / CoreEnv
├── Novara.Tests/              xUnit 单元测试
├── Services/                  UI 服务：StartupService / StickySync / ContextMenuService / CrashLogger /
│                              AutoBackupService / McpService / WindowsHelloService / ToastService /
│                              ReminderScheduler / ChunkedRender / HtmlSanitizer / RelayCommand 等
├── Pages/
│   ├── BasicMemoPage         备忘页
│   ├── FilePathPage          程序与脚本启动器页
│   ├── PlanPage              计划页（待办 + 便签）
│   ├── DiaryPage             记录页列表
│   ├── DiaryEditorPage       记录编辑器（WebView2 富文本 + Markdown）
│   ├── SettingsPage          设置页
│   ├── LockScreenPage        锁屏页
│   ├── SearchPage            全局搜索页
│   ├── TrashPage             回收站页
│   └── ToolsPage             工具页（数据概览 / MCP / 同步 / 快照 / 备份 / 归档 / 重置）
├── StickNoteHost/             桌面便签独立进程
├── NovaraMCP/                 MCP stdio 前端（单文件发布）
├── Novara.Server/             自托管同步服务端宿主（ASP.NET Core，单文件发布）
├── Novara.Sync.Server/        同步服务端逻辑库
├── Novara.Web/                网页阅读器/编辑器（托管于 /web）
├── SnapshotViewer/            快照 HTML 查看器源码（index.html + viewer.js/css）
├── deploy/                    部署文件（Docker compose + Caddy）
├── docs/                      公开文档
├── .github/                   GitHub 元数据（issue / PR 模板）
├── DiaryEditorJs/             WebView2 编辑器 bundle（Tiptap + markdown-it）
├── Installer/                 Inno Setup 安装脚本
└── Assets/                    图标（ico / png / svg logo）
```

---

## 28. 编码风格

项目遵循 [Microsoft C# 编码约定](https://learn.microsoft.com/zh-cn/dotnet/csharp/fundamentals/coding-style/coding-conventions) 与 [.NET 框架设计准则](https://learn.microsoft.com/zh-cn/dotnet/standard/design-guidelines/) 作为基础风格。构建保持零警告，CI 强制下限（覆盖率门、依赖与许可门）。在基础风格之上，项目自身的规约是：

- **Nullable 与隐式 using 已启用**；全程文件范围命名空间（`namespace X;`）；四空格缩进。
- **禁止用 `x:Bind` 绑定显示文本。** 面向用户的文字经 `x:Name` + 代码赋值（`App.GetString` 静态字典），因为 XAML 编译器可能把 `x:Bind` 绑定置为 Disabled 而使文字凭空空白。`x:Bind` 用于非文本绑定没有问题。
- **画刷与资源走访问器。** UI 代码经 `App.GetBrush("AppResourceKey")` 取画刷；不直接索引资源字典，不硬编码已存在为资源的颜色。XAML 侧用 `{ThemeResource ...}`。
- **危险红与品牌蓝是双轨的**：经典色板与类纸色板以同名资源键承载不同取值。新代码只引用资源键（`AppDanger*`、`AppPrimaryButton*`），不写十六进制字面量。
- **按钮必须带模板。** 只设 `Background` 不给 `ControlTemplate` 的 `Button` 会在指针悬停时闪系统色；使用 `Themes/Controls.xaml` 的共享样式（`NovaraPrimaryButtonStyle`、`NovaraOutlineButtonStyle`、`NovaraDangerButtonStyle`、`NovaraIconButtonStyle`）或提供完整模板。
- **存储值语言无关。** 中文字面量按原样写入数据文件；UI 文案来自 `AppResources.cs` 的五语言字典（五个语言块必须同步增删同一个键）。
- **每个用户可见的行为变更都随附测试。** 重要的新功能与 `Novara.Tests` 的 xUnit 测试同批落地；CI 保持套件全绿并强制覆盖率下限。
- **注释克制、只陈述约束**，不做叙述；周边代码应当自己说明自己。

---

## 27. 版本历史

| 版本 | 日期 | 内容 |
|------|------|------|
| 2.0 | 2026-08-07 | 四大标签页 + 设置页 + 隐私锁；加密存储 / 托盘 / 主题 / 双语 |
| 3.0 | 2026-08-12 | 桌面便签、全局搜索（Ctrl+K）、AES-256-GCM 升级 + 长密码、五语言、卡片回收站、系统级提醒、全局右键菜单 |
| 4.0 | 2026-08-18 | 卡片拖拽排序、待办桌面双向同步、日记 MD 导出、API 检测升级、分批渲染 / 崩溃日志 / 数据备份 / 写盘去抖、单元测试工程化 |
| 5.0 | 2026-08-19 | 记录页重定位（Format 字段 + MD 编辑器）、MCP Agent 接口（14 工具）、Windows Hello 解锁 |
| 5.1 | 2026-08-29 | MCP 审计日志、自动锁定与立即锁定、SHA-256 导出完整性头 |
| 5.2 | 2026-08-29 | 加密备份导出/导入（`.novaenc`）、同步锁定死循环根治 |
| 5.3 | 2026-08-31 | KDF 强化（格式 v3、3,000,000 次迭代）、Agent 权限中心、TOTP、随机生成器、命令面板、数据库健康检查、Host 整包部署 |
| 6.0 | 2026-09-06 | 动效设计系统、工作区、快速捕获、网络活动指示器、首启导览；五轮全域核验（约 250 项修复）与 MCP 安全加固 |
| 6.1 | 2026-09-06 | 修复：无过滤视图下新建空分组不再消失；工作区激活时 Toast 明确说明可见条件 |
| 6.2 | 2026-09-07 | 全页面弹窗小窗自适应；便签弹窗整页滚动；图标双向无限环选择器；编辑器正文占位符；备忘页区域化置顶与归属变化剥除；增量核验（4 项修复） |
| 7.0 | 2026-09-10 | **互联时代开启**：Novara Snapshot：加密自包含 HTML 查看器导出（`.novaenc` v4 容器）、浏览器只读查看器（本地 TOTP、深浅主题）、强制加密门槛、部署指南（novara.xin） |
| 8.0 | 2026-09-19 | **跨设备同步**：经由随安装包自带的自托管服务端做端到端加密同步（带版本号的密文存储、token 鉴权、设备注册与撤销）；网页阅读器支持受限编辑并重加密上传；库级冲突处理且保留被覆盖的那一版；设备中心与本地同步审计；全仓多轮发布前核验 |
| 9.0 | 2026-09-28 | **一条命令自托管**：官方 Docker 镜像、compose + Caddy 自动 HTTPS、运维命令行（space list/show/delete/rotate-secret）、服务端运行时升至 .NET 10、桌面便签重做、应用内检查更新；两轮发布前核验 |
| 9.1 | 2026-09-29 | 热修复：TOTP 行冻结根因为 WinUI 3 托管壳 GC 暗坑（注册表回强引用）、TOTP 进度条丝滑化、拖拽顺滑化、冷静期确认键首帧闪红、设置页品牌色状态 |
| 9.2 | 2026-09-30 | 热修复：关闭程序后提醒照常触发（任务计划程序 COM、区域无关开始边界、关闭电池门、任务写显式用户 SD）；提醒边框品牌蓝→暗红每秒平滑渐变；临期卡上移置顶区下方；到期弹窗呼吸边框；危险红单一来源类纸按款柔化；检查更新按钮提醒点 |
| 9.3 | 2026-10-07 | 热修复：首启向导重做为全屏七页导览（墨滴终章；欢迎页从点击位置化开）；日记/文档编辑器失败诊断（成因分派、可复制细节、重试、获取运行时链接、全链路日志），WebView2 运行时缺失或损坏不再静默失败；编辑器初始化加固（环境对象缓存 + 防重入旗标，根除「already initialized with a different CoreWebView2Environment」报错）；非中文系统下向导混语修复 |
| 9.4 | 2026-10-08 | 性能与加固：PBKDF2 派生密钥缓存（加密库保存从约 330 ms 降到毫秒以下）；移除三条中低端机型热路径（逐卡读注册表、每秒画刷重建、密码操作移出 UI 线程）；密码弹窗在飞全程锁定；提醒边框拖拽后保持；自托管服务端写路径栅栏防跨进程删除竞态 + CLI 修复（接受 `-` 开头空间 id、退出码契约、误拼子命令拒绝）；compose 默认标签回到 latest |
| 10.0 | 2026-10-08 | **可信基线**：Markdown 分屏预览（行级跟随）；发布物以 Sigstore keyless 签名（容器镜像与安装包）；可复现构建（SDK 精确钉版、NuGet 锁文件以锁定模式还原、Release 态路径映射、CI 内两趟发布逐字节比对）；公开双语威胁模型；代码签名政策；CI 依赖、许可证与覆盖率门禁 |
| 10.1 | 2026-10-09 | 热修复：提权实例下文件/文件夹/保存选择器静默失效根治（全部迁移 Win32 原生对话框）；无效路径「打开」按钮恒可点（点击给提示）；计划页提醒边框粗细随颜色同进度连续渐变（1→3px）；操作提示语义两态（报错=危险红叉经 AppDanger 双轨取色、成功=品牌蓝对勾，约 50 处调用点标注）；Sigstore 无密钥签名随版生效（signature.bundle 随 Release 附带） |
| 10.2 | 2026-10-10 | 体验重排：Markdown 分屏布局重做（标题移入源码列随滚动、水平分隔线废除、滚动区占满全高、两列尾部 80px 垫、分屏态标题可编辑、行级跟随含 titleH 常数换算）；工具栏按钮/撤销重做修改源码后预览即时刷新（setRangeText/execCommand 不触发 input 事件的历史问题，统一 syncAfterEdit）；分屏态输入不再跳底（autoResize 保存/恢复列滚动位） |
| 10.3 | 2026-10-11 | 修复：原生保存对话框按所选文件类型追加默认扩展名，并在写盘前兜底补全，恢复全部 12 处导出/备份路径的扩展名（10.1–10.2 回归；那些版本导出的文件完好，手动补后缀即可） |
| novara11 (11.0) | 2026-10-19 | **加固**：桌面端迁移 .NET 10；主库 v5 容器（Argon2id + 参数自描述 + SHA-256 免解锁预检）；同步分区增量上传；更新清单 ECDSA 签名（fail-closed）；备份快照完整性清单与 GFS 分层保留；应用内可选自动检查更新（默认关闭）；96 个弹窗宽度五档收敛与窗口自适应；深度检测双弹窗重构；多轮全量审查修复 470 余项 |
| novara11.R1 (11.1) | 2026-10-22 | **编辑器热修复**：恢复 HTML 插图（正确 `IShellItemArray` + 多选）、多图一次插入、图片选中态可在点空白/标题/Esc 时取消、工具栏命令后焦点留在编辑器；无数据、运行时或协议变更 |
| novara12 (12.0) | 2026-10-28 | **交互重构（「心手相应」）**：备忘/计划页卡片折叠胶囊（750 毫秒长按区分标题点击与拖拽）；展示模式三档与跟随记忆（手动折叠跨重启保留，并作为可选字段经加密同步漫游）；路径页实时属性行（停滞看门狗、三工位并发、悬浮详情、打开文件按钮）；API 条目卡上检测按钮；待办卡常驻「共 n 条 · 已完成 m」进度；按下连续性动效整修；计划页拖拽改布局缓存计算 |
| novara13 (13.0) | 2026-11-20 | **Novara Space 与时间胶囊**：`%LocalAppData%\Novara\seal` 下的独立密码加密空间（自有 Argon2id 包裹密钥、AES-256-GCM 容器、独立锁定、只在本机；不进入搜索、同步、MCP、快照与回收站）；时间胶囊 1 分钟–40 年并识别时钟回拨；`.novabundle` 导出导入；16 个 MCP 工具（`restore_item`、`get_auth_status`）；八页首启向导；欢迎页沙堡 100,072 颗粒子；贯穿备份、同步、空间与查看器的可靠性加固 |
| novara14 (14.0) | 2026-12-08 | **启动器版本（「器不厌精」）**：文件页升级为程序与脚本启动器（唯一启动按钮、可运行类型金色分隔线、启动配置：参数 / 起始目录 / 始终管理员、右键运行变体、错误分类 Toast）；API Key 工具重做（模型 ID 退出表单、官方模型按需拉取 + 一级只读 + 二/三级单选、星标替代删除、自定义 ID 保留）；探针数据集 v3（数值型期望值、用户数据集优先）；移除锁屏 13.x 自动探测（一律回车提交、30 分钟锁定统一）；安装器文件复制紧前清理全部四进程 |
| novara14.R3 (14.3) | 2027-01-02 | **安装器权限修复版**：新安装默认按当前用户安装，不再请求提权，并提供安装模式选择以支持所有用户安装；升级时沿用原来的安装模式（不会装出第二份）；无应用或数据格式变更 |
| novara14.R2 (14.2) | 2026-12-31 | **应用内更新修复版**：下载写入句柄在 SHA-256 校验前关闭，修复一键更新在进度条到达 100% 后因共享冲突失败的问题；软件内联系邮箱与公开文档统一改为 `novaraxin@163.com` |
| novara14.R1 (14.1) | 2026-12-16 | **稳定性与隐私修复版**：备忘编辑可靠性（先开弹窗再布局动态控件、失败重试、不留半填表单）；MCP 写入回滚与统一数据线程域、仅当前用户管道、连接上限、审计同步刷盘、密钥缓存指纹；远程日记图片隐私（默认拦截、受控图片下载器、大图分片回显）；`.ps1` 通过 PowerShell 启动；隐私锁欢迎文案与联系邮箱更新 |

---

> Novara 以「本地优先、简洁私密」为设计核心。所有数据属于用户，不离开本机；凡是离开的（快照与跨设备同步）都经过端到端加密，服务器只经手密文。
