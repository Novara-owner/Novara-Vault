# 代码签名政策

<p align="center"><a href="CODE_SIGNING_POLICY.md">English</a> · <strong>简体中文</strong></p>

> 另见：[核验你的下载](VERIFYING.zh-CN.md) —— 你可以自己动手做的校验。· [构建溯源](PROVENANCE.zh-CN.md) —— 一个版本是怎么造出来的。· [隐私政策](../PRIVACY.zh-CN.md)

**最后更新：** 2026-12-05

**Novara 不提供 Authenticode 代码签名。** 本项目没有 Authenticode 证书，安装包也没有用证书签名。因此 Windows 可能在首次运行时显示 SmartScreen 提示，Windows 显示的「发布者」也不是经过验证的身份。

这是明确写出的边界，不是疏漏：请校验字节，而不是相信 Windows 发布者名称。

## 签的是什么

- **Sigstore（无密钥）。** 自 10.1 起，发布工作流以 [Sigstore](https://www.sigstore.dev/) 的无密钥方式对 Windows 安装包与容器镜像签名。安装包的签名以 `signature.bundle` 随 Release 下发；镜像签名存放在镜像仓库。每份签名都附带一张短期证书，把仓库、工作流文件与 tag 钉死，并记入公开的透明度日志。
- **SHA-256。** 每个版本随附安装包的 `SHA256SUMS`；`latest.json` 携带同一哈希，供应用内更新器使用。
- **SBOM。** 每个服务端版本随附 Syft 生成的 SPDX SBOM。
- **Authenticode：没有。** 没有任何版本使用 Authenticode 签名，历史版本也没有追溯补签。

具体校验命令见 [VERIFYING.zh-CN.md](VERIFYING.zh-CN.md)。

## 角色与发布批准

Novara 由单一 GitHub 账号（[@Novara-owner](https://github.com/Novara-owner)）维护，该账号负责撰写、评审与发布改动。发布物由本仓库的 CI 工作流（[`.github/workflows/ci.yml`](../.github/workflows/ci.yml)）从打了 tag 的源码构建；Sigstore 签名也由同一条工作流产出。由于不存在 Authenticode 证书，也就不存在单独的 Authenticode 签名申请或证书批准步骤。

## 隐私

本项目的隐私政策是 [PRIVACY.zh-CN.md](../PRIVACY.zh-CN.md)（[English](../PRIVACY.md)）。一句话：Novara 是本地优先的，**除非你要求，它不会向我们或任何第三方传输信息**。

## 状态

现在不提供 Authenticode 签名，14.0 也不会添加。Windows 安装包首次运行时可能触发 SmartScreen；请先完成 SHA-256 校验，10.1 及以后版本再完成 Sigstore 签名校验，然后才选择「更多信息 → 仍要运行」。10.1 之前的安装包没有 `signature.bundle`，也未做追溯补签。

## 相关文档

- [核验你的下载](VERIFYING.zh-CN.md) —— 校验命令本身
- [构建溯源](PROVENANCE.zh-CN.md) —— 流水线、每个版本随附什么、以及我们不声称什么
- [PRIVACY.zh-CN.md](../PRIVACY.zh-CN.md) —— 程序怎么处理你的数据
- [LICENSE.md](../LICENSE.md) —— MIT
