# Novara Database Format (`data.novadb`)

This document describes the main local database, `data.novadb`, and the stand-alone reader
[`novadb_reference_reader.py`](novadb_reference_reader.py). It is written for anyone who wants to
inspect their own data without the application; the reader shares no code with the product.

**Scope.** This document covers the main database only. Encrypted backups and snapshots (`.novaenc`,
a different v4 container) and the sealed Space containers (`.novaseal`) are separate formats and are
not read by this reader. The main database never writes a version 4 file.

All integers are little-endian. `NOVA` is the four magic bytes `4E 4F 56 41`.

---

## 1. Version matrix

| Version | Header | Encryption flag | Key salt | Body |
|---|---|---|---|---|
| **1** | 22 B | `0` = plaintext, `1` = AES-CBC | `security.dat` for CBC | plaintext: JSON; CBC: IV(16) + ciphertext of GZip(JSON) |
| **2** | 22 B | `1` only | `security.dat` | nonce(12) + tag(16) + ciphertext of GZip(JSON), AES-256-GCM |
| **3** | 22 B | `1` only | `security.dat` | same as v2; PBKDF2 iterations are 3,000,000 |
| **5** | 63 B | `0` = plaintext, `1` = AES-256-GCM | in the header | plaintext: JSON; encrypted: nonce(12) + tag(16) + ciphertext of GZip(JSON) |

Version 4 exists only for encrypted backups and snapshots (44-byte self-contained header). It is not
a main-database version and is rejected by this reader on purpose.

Version 1 plaintext is the canonical plaintext form: disabling the privacy lock rewrites the database
as version 1 plaintext. Version 5 plaintext exists too (the v5 header stays in place when the lock is
turned off); its integrity field covers the JSON body directly.

---

## 2. Headers

### 2.1 Versions 1–3: 22 bytes

| Offset | Size | Field |
|---|---|---|
| 0 | 4 | magic `NOVA` |
| 4 | 1 | version (`1`, `2` or `3`) |
| 5 | 1 | encryption flag (`0` plaintext, `1` encrypted) |
| 6 | 16 | MD5 of the plaintext JSON — **v1 only**; zero for v2/v3 |

The MD5 field is an integrity check, not a password check. For v2/v3 it is unused; AES-GCM's
authentication tag is the integrity check.

### 2.2 Version 5: 63 bytes

| Offset | Size | Field |
|---|---|---|
| 0 | 4 | magic `NOVA` |
| 4 | 1 | version = `5` |
| 5 | 1 | encryption flag (`0` plaintext, `1` encrypted) |
| 6 | 1 | KDF algorithm: `0` = PBKDF2-SHA256, `1` = Argon2id |
| 7 | 4 | iterations (PBKDF2 count, or Argon2id time cost) |
| 11 | 4 | memory cost in KiB (Argon2id only; 0 for PBKDF2 and plaintext) |
| 15 | 16 | per-database KDF salt |
| 31 | 32 | SHA-256 of the body |

The first 31 bytes (magic through salt) are the **associated data (AAD)** for AES-256-GCM. The tag
therefore authenticates the version, flag, KDF parameters and salt together with the ciphertext.

For a plaintext v5 file the KDF fields (bytes 6–30) are all zero and the SHA-256 at offset 31 covers
the JSON body. For an encrypted v5 file it covers the encrypted body, so damage can be detected before
running the KDF.

---

## 3. Key derivation and encryption

### 3.1 Pipeline

The plaintext is always UTF-8 JSON. Encryption is always:

```
JSON (UTF-8) -> GZip -> AES -> header + body
```

Version 1 CBC uses PKCS#7 padding and a random 16-byte IV; versions 2, 3 and 5 use AES-256-GCM with a
random 12-byte nonce and a 16-byte tag. The GCM frame is `nonce || tag || ciphertext`; note that this
is not the `ciphertext || tag` order some libraries expect, so split it explicitly.

### 3.2 PBKDF2

The key is 32 bytes from PBKDF2-HMAC-SHA256:

| Version | Iterations |
|---|---|
| v1 CBC, v2 | 100,000 |
| v3 | 3,000,000 |
| v5 with algorithm `0` | the count in the header (accepted window: 1,000–5,000,000) |

### 3.3 Argon2id (v5 algorithm `1`)

The defaults written by the product are Argon2id v1.3 with:

- time cost 3, memory 64 MiB (65,536 KiB), parallelism 1, 32-byte output;
- the header may carry other values; the reader accepts time 1–100 and memory 8 MiB–4 GiB.

### 3.4 `security.dat` (v1–v3 only)

Versions 1–3 keep the key salt outside the database, in `%LocalAppData%\Novara\security.dat` next to
`data.novadb`. It is a small JSON object; the reader uses only `DeriveSalt`:

```json
{
  "HashSalt": "base64...",
  "DeriveSalt": "base64...",
  "Hash": "base64...",
  "Version": 2
}
```

`DeriveSalt` is 32 random bytes, base64-encoded. The file also stores a salted password hash used by
the application's lock screen; the reference reader does not need it for decryption and does not
modify it. Version 5 databases are self-contained and do not need `security.dat` for decryption.

---

## 4. Reading a database

1. Read the first 6 bytes; reject anything whose magic is not `NOVA` or whose flag/version pair is not
   in the matrix above.
2. For v1–v3, read the 22-byte header; for v5, read all 63 bytes.
3. For v5, verify `SHA-256(body)` against header bytes 31–63 before deriving any key.
4. Derive the key and decrypt:
   - v1 plaintext: the body is JSON; verify the MD5.
   - v1 CBC: split IV (16 bytes), AES-CBC-decrypt, unpad, GZip-decompress, verify the MD5.
   - v2/v3: split nonce/tag/ciphertext, AES-256-GCM-decrypt, GZip-decompress.
   - v5: split nonce/tag/ciphertext, AES-256-GCM-decrypt with header bytes 0–30 as AAD, GZip-decompress.
5. Parse the result as UTF-8 JSON.

GZip output is capped at 256 MiB, matching the product, so a crafted file cannot expand without a
limit. Authentication failures, bad padding, MD5/SHA-256 mismatches and malformed JSON are reported as
errors; they are never silently ignored.

---

## 5. Reference reader

```bash
pip install cryptography
pip install argon2-cffi          # only for v5 Argon2id databases

python docs/novadb_reference_reader.py data.novadb --info
python docs/novadb_reference_reader.py data.novadb --password "your password" --out plain.json
python docs/novadb_reference_reader.py data.novadb --password "your password" --print
```

- `--info` prints the header (version, flag, KDF parameters, salt, integrity) and exits without a
  password.
- `--security PATH` points at a different `security.dat`; by default the reader looks next to the
  database.
- `--out FILE` writes the decrypted JSON; without `--out` or `--print` the reader only prints a
  summary.
- The reader never modifies the database or `security.dat`. Reading a running application's database
  is normally safe because Windows allows shared reads, but copying the file first is the safest
  option if another process is writing.
- A password passed on the command line may appear in process listings; omit `--password` to be
  prompted instead.

This is a read-only inspection tool. It cannot recover a forgotten password, repair a damaged file, or
rebuild a database. Keep a backup before experimenting.
