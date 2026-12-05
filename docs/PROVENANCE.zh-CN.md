# 构建溯源

<p align="center"><a href="PROVENANCE.md">English</a> · <strong>简体中文</strong></p>

> 另见：[校验你的下载](VERIFYING.zh-CN.md)——核验一个版本时具体要跑的命令。 · [威胁模型](threat-model.zh-CN.md)——保护资产、攻击者、安全假设与非目标。 · [SECURITY.zh-CN.md](../SECURITY.zh-CN.md)

**最近更新：** 2026-10-08 · **适用范围：** Novara 10.0 及以后（标注处）

## 这一页是什么

这是「**一个 Novara 版本是怎么被生产出来的**」的单一出处：流水线跑了什么、每个版本附带什么、构建被钉到什么程度，以及同样重要的——我们**不**声称什么。[VERIFYING.zh-CN.md](VERIFYING.zh-CN.md) 回答「**怎么核验**一次下载」；本页回答「你**拿什么去核验**」。

## 流水线

版本由本仓库的 CI 工作流（[`.github/workflows/ci.yml`](../.github/workflows/ci.yml)）在版本 tag 上产出，**自 10.0 起 Windows 安装包也在其中**。9.4.0 及以前，安装包由发布机从**同一份源码**打包（见下）。

| 阶段 | 做什么 | 能否拦住发布？ |
|---|---|---|
| 构建与测试 | 以锁定模式还原依赖、以 Release 构建核心与三个服务端工程、跑全量单元测试，并对测试跑一次 80% 行覆盖率门禁 | 能 |
| 依赖与许可证审计 | 扫描全部工程的已知漏洞并**在任何 Critical 公告上直接失败**；记录 High 待人工复核；校对已提交的第三方许可证清单 | 能（Critical） |
| 桌面构建 | 构建 WinUI 桌面应用 | 能 |
| 发布产物 | 发布自包含的同步服务端可执行文件 | 能 |
| 打包安装包 | 手动触发；构建 Windows 安装包，并比对两趟发布是否逐字节一致 | 能 |
| 签名 | **10.1 起**对容器镜像与安装包做 Sigstore 签名（不是 Authenticode，见下） | 能 |

**自 10.0 起，Windows 安装包由 CI 工作流从打了 tag 的源码构建**，作为附件挂到 Release 页；Sigstore 签名自 10.1 起由同一条流水线完成——不靠手工（10.0.0 未附签名包）。9.4.0 及以前，安装包由发布机从**同一份源码**打出。安装包**没有 Authenticode 签名**——见[《代码签名政策》](CODE_SIGNING_POLICY.zh-CN.md)。

## 每个版本附带什么

| 附件 | 钉住的是什么 |
|---|---|
| `Novara_Setup_x.y.z.exe` | Windows 安装包 |
| `SHA256SUMS` | 安装包的 SHA-256 |
| `IMAGES.txt` | 容器镜像的精确 digest——GHCR 与 Docker Hub 是同一个 digest |
| `novara-sync-x.y.z.spdx.json` | 软件物料清单（SPDX，Syft 生成） |
| `signature.bundle` | **10.1 起**安装包的 Sigstore 签名包 |

## 构建被钉到什么程度（10.0 及以后）

- **SDK 版本**在 `global.json` 里精确钉死并**关闭 roll-forward**，编译器与 SDK 自带的构建工具无法静默漂移。
- **依赖**由入库的 NuGet 锁文件钉住，且 CI 以**锁定模式**还原：一旦解析结果与锁文件对不上，还原**直接失败**，而不是悄悄换成别的版本。
- **源码路径**在发布构建里被映射到中性根目录，因此出厂二进制不携带构建机的目录结构。
- **发布产物在 Level 1 上可复现**——同一冻结提交、同一环境，产出逐字节相同。发布流程要求在发布前**构建两次并逐文件比对**、**编译安装包两次并比对哈希**。

## 我们**不**声称什么

我们宁可把边界说清，也不愿让你以为我们做到了做不到的事。

- **不能从本公开仓库复现。** 本仓库是**发布快照**：发布前会剥掉注释、并移除少量与机器绑定的构建设置。剥注释不改变编译产物，但净化同时改写了**会进安装包**的文件（辅助用的 `.cmd` 脚本），因此从公开树构建**无法**复现已发布的字节。复现的基准是**我们开发仓里的那个冻结提交**，且每个版本都会记录其工具链版本。
- **不能跨机器复现。** Level 1 的含义是**同一环境**。另一套 Visual Studio / Windows SDK 会带来不同的 XAML 与资源编译器，产物随之改变。我们宁可如实记录工具链，也不假装它无关紧要。
- **安装包没有 Authenticode 签名**，首次运行时 SmartScreen 仍可能提示，Windows 也不显示经过验证的发布者——见 [VERIFYING.zh-CN.md](VERIFYING.zh-CN.md)。
- **出厂二进制包含调试信息。** 我们随 exe 一起提供 `.pdb`，这样你机器上的崩溃报告才能指出**确切的源码行号**。发布构建已把源码路径映射到中性根目录，但调试元数据里仍记录着本次构建自身的文件布局。
- **没有第三方独立审计。** OpenSSF Scorecard 是自动化评分，威胁模型是我们自己写的。二者都不是第三方安全审计。

## 签名（10.1 及以后）

自 10.1 起，容器镜像与安装包以 [Sigstore](https://www.sigstore.dev/) 的**无密钥**方式签名，由产出该版本的**同一个工作流**完成；10.0.0 未附签名包（签名作业的首跑失败已订正，见[校验你的下载](VERIFYING.zh-CN.md)）。这**不是 Authenticode**：它证明的是「哪个工作流、哪个仓库、哪个 tag 产出了这些字节」，Windows 仍不会为安装包显示经过验证的发布者。没有可被窃取的长期签名私钥：每份签名都附带一张短期证书，把仓库、工作流文件与 tag 钉死，并记入公开的透明度日志。校验命令见 [VERIFYING.zh-CN.md](VERIFYING.zh-CN.md)。

### 版本标签签名

每个版本标签都经**加密签名**。仓库使用 SSH 签名密钥为标签签名（`gpg.format = ssh`、`tag.gpgSign = true`），对应公钥已在 GitHub 注册为签名密钥——推送后的标签在发布页显示 **Verified** 徽标，任何人都可以本地验证：

```
git ssh-verify <(curl -s https://github.com/Novara-owner.keys) "$(git cat-file tag vX.Y.Z)"
```

或在自有密钥环中直接 `git tag -v vX.Y.Z`。没有有效签名的标签不用作发布锚点；该要求同样写入发布流程（[DEVELOPMENT.zh-CN.md](DEVELOPMENT.zh-CN.md) §24）。

## 相关文档

- [校验你的下载](VERIFYING.zh-CN.md)——核验命令本身
- [威胁模型](threat-model.zh-CN.md)——产品保护什么、不保护什么
- [SECURITY.zh-CN.md](../SECURITY.zh-CN.md)——报告漏洞、支持版本、开发者承诺
- [DEVELOPMENT.zh-CN.md](DEVELOPMENT.zh-CN.md)——应用内部是怎么搭的
- [BUILD.zh-CN.md](BUILD.zh-CN.md)——你自己从源码构建
