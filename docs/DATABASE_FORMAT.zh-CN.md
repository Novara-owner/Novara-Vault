# Novara 数据库格式（`data.novadb`）

本文描述主数据库 `data.novadb` 的磁盘格式，以及独立的参考读取器
[`novadb_reference_reader.py`](novadb_reference_reader.py)。读取器不与产品共享任何代码，任何人都能在不安装 Novara 的情况下检查自己的数据。

**范围。** 本文只覆盖主数据库。加密备份/快照（`.novaenc`，另一种 v4 容器）与私密空间容器（`.novaseal`）是独立格式，本读取器不处理；主数据库也不会写出 v4 文件。

所有整数均为小端序。`NOVA` 是四个魔数字节 `4E 4F 56 41`。

---

## 1. 版本矩阵

| 版本 | 头部 | 加密标记 | 密钥盐 | 数据体 |
|---|---|---|---|---|
| **1** | 22 B | `0` = 明文，`1` = AES-CBC | CBC 取 `security.dat` | 明文：JSON；CBC：IV(16) + GZip(JSON) 的密文 |
| **2** | 22 B | 仅 `1` | `security.dat` | nonce(12) + tag(16) + GZip(JSON) 的密文，AES-256-GCM |
| **3** | 22 B | 仅 `1` | `security.dat` | 同 v2；PBKDF2 迭代数为 3,000,000 |
| **5** | 63 B | `0` = 明文，`1` = AES-256-GCM | 头内自带 | 明文：JSON；加密：nonce(12) + tag(16) + GZip(JSON) 的密文 |

版本 4 只用于加密备份与快照（44 字节自包含头），不是主数据库版本；本读取器会明确拒绝。

版本 1 明文是标准的明文形态：关闭隐私锁后，数据库会重写为 v1 明文。v5 也有明文形态（关闭锁时保留 v5 头）；它的完整性字段直接覆盖 JSON 数据体。

---

## 2. 头部结构

### 2.1 版本 1–3：22 字节

| 偏移 | 大小 | 字段 |
|---|---|---|
| 0 | 4 | 魔数 `NOVA` |
| 4 | 1 | 版本（`1`、`2` 或 `3`） |
| 5 | 1 | 加密标记（`0` 明文，`1` 加密） |
| 6 | 16 | 明文 JSON 的 MD5——**仅 v1**；v2/v3 为零 |

MD5 字段是完整性校验，不是密码校验。v2/v3 不使用它，完整性由 AES-GCM 的认证标签承担。

### 2.2 版本 5：63 字节

| 偏移 | 大小 | 字段 |
|---|---|---|
| 0 | 4 | 魔数 `NOVA` |
| 4 | 1 | 版本 = `5` |
| 5 | 1 | 加密标记（`0` 明文，`1` 加密） |
| 6 | 1 | KDF 算法：`0` = PBKDF2-SHA256，`1` = Argon2id |
| 7 | 4 | 迭代数（PBKDF2 次数，或 Argon2id 时间成本） |
| 11 | 4 | 内存成本 KiB（仅 Argon2id；PBKDF2 与明文为 0） |
| 15 | 16 | 每库独立的 KDF 盐 |
| 31 | 32 | 数据体的 SHA-256 |

前 31 字节（魔数到盐）是 AES-256-GCM 的**附加认证数据（AAD）**。因此标签同时认证了版本、标记、KDF 参数、盐与密文。

对 v5 明文，第 6–30 字节的 KDF 字段全为零，偏移 31 的 SHA-256 直接覆盖 JSON 数据体；对加密 v5，它覆盖密文数据体，因此在运行 KDF 之前就能发现磁盘损坏。

---

## 3. 密钥派生与加密

### 3.1 处理链

明文始终是 UTF-8 JSON，加密始终为：

```
JSON (UTF-8) -> GZip -> AES -> 头部 + 数据体
```

v1 CBC 使用 PKCS#7 填充与随机 16 字节 IV；v2、v3、v5 使用 AES-256-GCM，随机 12 字节 nonce 与 16 字节 tag。GCM 数据体的排列是 `nonce || tag || ciphertext`，不是部分库默认的 `ciphertext || tag`，读取时必须显式拆分。

### 3.2 PBKDF2

密钥为 32 字节，PBKDF2-HMAC-SHA256：

| 版本 | 迭代数 |
|---|---|
| v1 CBC、v2 | 100,000 |
| v3 | 3,000,000 |
| v5 且算法为 `0` | 头内数值（接受窗口 1,000–5,000,000） |

### 3.3 Argon2id（v5 算法 `1`）

产品写出的默认参数为 Argon2id v1.3：

- 时间成本 3，内存 64 MiB（65,536 KiB），并行度 1，输出 32 字节；
- 头部可以携带其他值；读取器接受时间 1–100、内存 8 MiB–4 GiB。

### 3.4 `security.dat`（仅 v1–v3）

v1–v3 的密钥盐不在数据库内，而在与 `data.novadb` 同目录的 `%LocalAppData%\Novara\security.dat`。它是一个小型 JSON 对象，读取器只使用 `DeriveSalt`：

```json
{
  "HashSalt": "base64...",
  "DeriveSalt": "base64...",
  "Hash": "base64...",
  "Version": 2
}
```

`DeriveSalt` 是 32 个随机字节的 base64。文件里还有应用锁屏使用的加盐密码哈希；参考读取器解密不需要它，也不会修改它。v5 数据库自包含，解密不需要 `security.dat`。

---

## 4. 读取流程

1. 读取前 6 字节；魔数不是 `NOVA`，或版本/标记组合不在上表矩阵内，直接报错。
2. v1–v3 读取 22 字节头；v5 读取完整 63 字节头。
3. v5 先用头部 31–63 的 SHA-256 校验数据体，再派生任何密钥。
4. 派生密钥并解密：
   - v1 明文：数据体就是 JSON；校验 MD5。
   - v1 CBC：拆出 IV（16 字节），AES-CBC 解密、去填充、GZip 解压，再校验 MD5。
   - v2/v3：拆 nonce/tag/密文，AES-256-GCM 解密，GZip 解压。
   - v5：拆 nonce/tag/密文，以头部 0–30 字节为 AAD 做 AES-256-GCM 解密，GZip 解压。
5. 将结果按 UTF-8 JSON 解析。

GZip 输出上限为 256 MiB，与产品一致，避免构造文件无限膨胀。认证失败、填充错误、MD5/SHA-256 不匹配、JSON 非法都会明确报错，不会被静默忽略。

---

## 5. 参考读取器

```bash
pip install cryptography
pip install argon2-cffi          # 仅 v5 Argon2id 库需要

python docs/novadb_reference_reader.py data.novadb --info
python docs/novadb_reference_reader.py data.novadb --password "你的密码" --out plain.json
python docs/novadb_reference_reader.py data.novadb --password "你的密码" --print
```

- `--info` 打印头部（版本、标记、KDF 参数、盐、完整性），不需要密码。
- `--security PATH` 指定其他位置的 `security.dat`；默认读取数据库同目录。
- `--out FILE` 写出解密后的 JSON；不给 `--out` 也不给 `--print` 时只打印摘要。
- 读取器绝不修改数据库或 `security.dat`。应用运行时通常也能安全读取（Windows 允许共享读），但若另一进程正在写入，先复制一份最稳妥。
- 命令行传入的密码可能出现在进程列表里；建议省略 `--password`，按提示输入。

这是只读检查工具：不能找回忘记的密码、修复损坏文件或重建数据库。实验前请先备份。
