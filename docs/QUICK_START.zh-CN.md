# 快速入门

[English](QUICK_START.md) · 简体中文

从下载到日常使用共五步。Novara 本地优先：一切都在你机器上的单一数据文件里，除非你主动要求，什么都不外发。

## 1. 下载并安装

从 [Releases](https://github.com/Novara-owner/Novara-Vault/releases) 页（或 [README](../README.zh-CN.md) 中链接的官网）获取最新安装包。需要的话可以校验下载——[docs/VERIFYING.zh-CN.md](VERIFYING.zh-CN.md) 描述了 SHA-256 与 Sigstore 校验（安装包没有 Authenticode 签名，Windows 可能显示 SmartScreen 提示）。运行安装器；除常规 UAC 提示外无需管理员权限。

> **系统提示：** Novara 可在 Windows 10 2004（内部版本 19041）及以上、Windows 11，x64 上运行。Windows 10 已于 2025 年 10 月 14 日结束支持；Novara 仍可在其上运行，但不再承诺 Windows 10 的安全更新。

## 2. 走一遍首启向导

首次启动有简短的欢迎向导（八页），介绍标签页、隐私锁、Novara Space 与数据模型。之后可随时在 设置 → 欢迎页展示 重放。

## 3. 设置隐私锁（建议）

设置 → 隐私访问锁 可设置锁密码。开启后数据文件以 AES-256-GCM 加密，应用在闲置后自动锁定。设计上没有密码找回，请选择记得住的密码。之后可开启 Windows Hello 作为便捷解锁门。

## 4. 认识四个标签页

- **备忘** —— 分组管理账号、密钥与笔记；最敏感的分区。
- **程序与脚本启动器** —— 把 BAT / CMD / PS1 / EXE 等程序与脚本收进卡片，一键启动；路径存在性即运行前健康检查。
- **计划** —— 带子任务的待办卡与便签；便签可钉在桌面。
- **记录** —— 日记与文档，富文本编辑器、全文搜索与回收站。

Ctrl+K 随处唤起全局搜索；设置页页脚显示当前版本。

## 5. 知道数据在哪

一切都在 `%LocalAppData%\Novara`（`data.novadb` 与锁文件）。工具 → 数据备份 可导出加密的 `.novaenc` 备份——请留一份在机器之外。工具 → 安全快照 生成可分享的加密快照；同步（自部署）与 MCP Agent 接口是可选功能，见 [docs/MCP.zh-CN.md](MCP.zh-CN.md) 与 [docs/BUILD.zh-CN.md](BUILD.zh-CN.md)。

**可选——Novara Space：** 从汉堡菜单进入并设置独立密码。封存的文件与文件夹、时间胶囊都存放在 `%LocalAppData%\Novara\seal\`，与主数据库分离：不进入搜索、不参与同步、不对 MCP 暴露、不进快照与回收站。需要带走时单独导出 `.novabundle`；忘记空间密码意味着封存内容无法找回。

开发与自部署见 [docs/BUILD.zh-CN.md](BUILD.zh-CN.md)。
