#!/usr/bin/env python3
"""novadb_reference_reader.py - an independent reader for Novara's main database (data.novadb).

The format is documented in "docs/DATABASE_FORMAT.md". This reader is the executable proof: it
shares no code with the product (no .NET, no project imports), reads the file headers, derives keys
with PBKDF2 or Argon2id, decrypts AES-256-GCM/CBC, decompresses GZip and prints the JSON.

Dependencies
------------
    pip install cryptography
    pip install argon2-cffi      # only needed for v5 databases whose header says Argon2id

It only reads. The one write it can perform is `--out FILE`, which writes the decrypted JSON to a
path you choose. Without `--out` or `--print` it prints a short summary; `--info` stops after the
header and never asks for a password.

Usage
-----
    python docs/novadb_reference_reader.py data.novadb --info
    python docs/novadb_reference_reader.py data.novadb --password "..." --out plain.json
    python docs/novadb_reference_reader.py data.novadb --password "..." --print
    python docs/novadb_reference_reader.py data.novadb --security security.dat --password "..."

For v1/v2/v3 encrypted databases the key salt lives in the sibling `security.dat` (the product's
password-verification file); pass `--security` if it is not next to the database. v5 databases are
self-contained and ignore `security.dat` for decryption.
"""

from __future__ import annotations

import argparse
import base64
import getpass
import gzip
import hashlib
import io
import json
import os
import struct
import sys

try:
    from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes
    from cryptography.hazmat.primitives.ciphers.aead import AESGCM
    from cryptography.hazmat.primitives.padding import PKCS7
except ImportError:  # pragma: no cover - dependency check only
    sys.stderr.write("this reader needs AES: pip install cryptography\n")
    raise SystemExit(2)

MAGIC = b"NOVA"
LEGACY_HEADER_SIZE = 4 + 1 + 1 + 16          # 22
V5_HEADER_SIZE = 4 + 1 + 1 + 1 + 4 + 4 + 16 + 32  # 63
V5_AAD_SIZE = 31                              # magic .. salt

NONCE_SIZE = 12
TAG_SIZE = 16
IV_SIZE = 16
KEY_SIZE = 32

V1_ITERATIONS = 100_000
V3_ITERATIONS = 3_000_000
V5_ITERATIONS_MIN = 1_000
V5_ITERATIONS_MAX = 5_000_000
V5_ARGON2_ITERATIONS_MAX = 100
V5_ARGON2_MEMORY_MIN_KIB = 8 * 1024
V5_ARGON2_MEMORY_MAX_KIB = 4 * 1024 * 1024

KDF_PBKDF2_SHA256 = 0x00
KDF_ARGON2ID = 0x01

MAX_DECOMPRESSED_BYTES = 256 * 1024 * 1024  # same ceiling as the product


class FormatError(Exception):
    """Every structural or authentication problem; the message names the rule that failed."""


def le32(data: bytes) -> int:
    return struct.unpack("<I", data)[0]


def aes_gcm_decrypt(key: bytes, body: bytes, aad: bytes | None) -> bytes:
    """The product stores nonce(12) + tag(16) + ciphertext; AESGCM wants ciphertext || tag."""
    if len(body) < NONCE_SIZE + TAG_SIZE + 1:
        raise FormatError("encrypted body is shorter than nonce + tag + 1 byte")
    nonce = body[:NONCE_SIZE]
    tag = body[NONCE_SIZE:NONCE_SIZE + TAG_SIZE]
    cipher = body[NONCE_SIZE + TAG_SIZE:]
    try:
        return AESGCM(key).decrypt(nonce, cipher + tag, aad)
    except Exception as exc:  # noqa: BLE001 - wrong key and tampering are the same user error
        raise FormatError("AES-256-GCM authentication failed (wrong password or damaged file)") from exc


def aes_cbc_decrypt(key: bytes, body: bytes) -> bytes:
    if len(body) < IV_SIZE + 1:
        raise FormatError("encrypted body is shorter than the 16-byte IV + ciphertext")
    iv = body[:IV_SIZE]
    ciphertext = body[IV_SIZE:]
    try:
        decryptor = Cipher(algorithms.AES(key), modes.CBC(iv)).decryptor()
        padded = decryptor.update(ciphertext) + decryptor.finalize()
        unpadder = PKCS7(128).unpadder()
        return unpadder.update(padded) + unpadder.finalize()
    except Exception as exc:  # noqa: BLE001 - bad padding is a wrong-key symptom on CBC
        raise FormatError("AES-CBC decryption failed (wrong password or damaged file)") from exc


def pbkdf2_key(password: str, salt: bytes, iterations: int) -> bytes:
    return hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt, iterations, KEY_SIZE)


def argon2id_key(password: str, salt: bytes, iterations: int, memory_kib: int) -> bytes:
    try:
        from argon2.low_level import Type, hash_secret_raw
    except ImportError as exc:  # pragma: no cover - dependency check only
        raise FormatError("this database uses Argon2id: pip install argon2-cffi") from exc
    return hash_secret_raw(
        secret=password.encode("utf-8"),
        salt=salt,
        time_cost=iterations,
        memory_cost=memory_kib,
        parallelism=1,
        hash_len=KEY_SIZE,
        type=Type.ID,
        version=19,  # Argon2 v1.3, the version the product writes
    )


def gunzip(data: bytes) -> bytes:
    out = bytearray()
    try:
        with gzip.GzipFile(fileobj=io.BytesIO(data)) as gz:
            while True:
                chunk = gz.read(1024 * 1024)
                if not chunk:
                    break
                out.extend(chunk)
                if len(out) > MAX_DECOMPRESSED_BYTES:
                    raise FormatError("decompressed payload exceeds the 256 MiB safety limit")
    except FormatError:
        raise
    except Exception as exc:  # noqa: BLE001 - any gzip failure is a damaged payload
        raise FormatError("GZip decompression failed (damaged payload)") from exc
    return bytes(out)


class Header:
    """The fixed header plus the remaining body bytes."""

    def __init__(self, raw: bytes):
        if len(raw) < 6:
            raise FormatError("file is shorter than the 6-byte container prefix")
        if raw[:4] != MAGIC:
            raise FormatError("not a Novara main database: magic is not NOVA")

        self.version = raw[4]
        self.encrypted = raw[5] == 1
        self.flag_byte = raw[5]
        self.body = b""
        self.md5 = None
        self.integrity = None
        self.aad = None
        self.kdf = None
        self.iterations = None
        self.memory_kib = None
        self.salt = None

        if self.flag_byte not in (0, 1):
            raise FormatError(f"unknown encryption flag {self.flag_byte}")

        if self.version in (1, 2, 3):
            if len(raw) < LEGACY_HEADER_SIZE:
                raise FormatError(f"version {self.version} needs the 22-byte header")
            if self.version >= 2 and not self.encrypted:
                raise FormatError(f"version {self.version} plaintext does not exist")
            if self.version == 1:
                self.md5 = raw[6:LEGACY_HEADER_SIZE]
            self.body = raw[LEGACY_HEADER_SIZE:]
            return

        if self.version == 4:
            raise FormatError("version 4 is an encrypted backup/snapshot container, not data.novadb")

        if self.version != 5:
            raise FormatError(f"unsupported main-database version {self.version}")
        if len(raw) < V5_HEADER_SIZE:
            raise FormatError("version 5 needs the 63-byte header")

        algo = raw[6]
        iterations = le32(raw[7:11])
        memory_kib = le32(raw[11:15])
        salt = raw[15:31]
        self.integrity = raw[31:V5_HEADER_SIZE]
        self.aad = raw[:V5_AAD_SIZE]
        self.body = raw[V5_HEADER_SIZE:]

        if not self.encrypted:
            if raw[6:V5_AAD_SIZE] != b"\x00" * (V5_AAD_SIZE - 6):
                raise FormatError("a plaintext v5 database must carry zero KDF fields")
            return

        if algo not in (KDF_PBKDF2_SHA256, KDF_ARGON2ID):
            raise FormatError(f"unsupported v5 KDF algorithm id {algo}")
        if algo == KDF_ARGON2ID:
            if not (1 <= iterations <= V5_ARGON2_ITERATIONS_MAX):
                raise FormatError(f"v5 Argon2id time cost {iterations} is outside the accepted window")
            if not (V5_ARGON2_MEMORY_MIN_KIB <= memory_kib <= V5_ARGON2_MEMORY_MAX_KIB):
                raise FormatError(f"v5 Argon2id memory {memory_kib} KiB is outside the accepted window")
        else:
            if not (V5_ITERATIONS_MIN <= iterations <= V5_ITERATIONS_MAX):
                raise FormatError(f"v5 PBKDF2 iteration count {iterations} is outside the accepted window")
            if memory_kib != 0:
                raise FormatError("v5 PBKDF2 databases must carry memoryKiB = 0")

        self.kdf = algo
        self.iterations = iterations
        self.memory_kib = memory_kib
        self.salt = salt

    @property
    def requires_security_file(self) -> bool:
        return self.encrypted and self.version in (1, 2, 3)

    def describe(self) -> str:
        lines = [
            f"version: {self.version}",
            f"encrypted: {'yes' if self.encrypted else 'no'}",
            f"header bytes: {V5_HEADER_SIZE if self.version == 5 else LEGACY_HEADER_SIZE}",
            f"body bytes: {len(self.body)}",
        ]
        if self.version == 5:
            lines.append("kdf: Argon2id" if self.kdf == KDF_ARGON2ID else
                         ("kdf: PBKDF2-SHA256" if self.kdf == KDF_PBKDF2_SHA256 else "kdf: none (plaintext)"))
            if self.encrypted:
                lines.append(f"iterations: {self.iterations}")
                lines.append(f"memoryKiB: {self.memory_kib}")
                lines.append(f"salt: {self.salt.hex()}")
            lines.append(f"integrity SHA-256: {self.integrity.hex()}")
        elif self.version == 1 and self.md5 is not None:
            lines.append(f"md5: {self.md5.hex()}")
        if self.requires_security_file:
            lines.append("key salt: security.dat (DeriveSalt)")
        return "\n".join(lines)


def load_derive_salt(path: str) -> bytes:
    try:
        with open(path, "r", encoding="utf-8-sig") as fh:
            record = json.load(fh)
    except OSError as exc:
        raise FormatError(f"cannot read security.dat: {exc}") from exc
    except json.JSONDecodeError as exc:
        raise FormatError("security.dat is not valid JSON") from exc
    value = record.get("DeriveSalt") or record.get("deriveSalt")
    if not value:
        raise FormatError("security.dat has no DeriveSalt")
    try:
        salt = base64.b64decode(value, validate=True)
    except Exception as exc:  # noqa: BLE001 - any base64 failure is the same malformed file
        raise FormatError("security.dat DeriveSalt is not valid base64") from exc
    if len(salt) != KEY_SIZE:
        raise FormatError(f"security.dat DeriveSalt must be {KEY_SIZE} bytes, got {len(salt)}")
    return salt


def decrypt(header: Header, password: str | None, security_path: str) -> bytes:
    if header.version == 5:
        assert header.integrity is not None
        if hashlib.sha256(header.body).digest() != header.integrity:
            raise FormatError("v5 SHA-256 integrity check failed (damaged file)")

    if not header.encrypted:
        plain = header.body
    elif header.version == 5:
        assert header.kdf is not None and header.salt is not None and header.aad is not None
        if not password:
            raise FormatError("this database is encrypted; pass --password")
        key = (argon2id_key(password, header.salt, header.iterations, header.memory_kib)
               if header.kdf == KDF_ARGON2ID
               else pbkdf2_key(password, header.salt, header.iterations))
        plain = gunzip(aes_gcm_decrypt(key, header.body, header.aad))
    else:
        if not password:
            raise FormatError("this database is encrypted; pass --password")
        salt = load_derive_salt(security_path)
        if header.version == 1:
            key = pbkdf2_key(password, salt, V1_ITERATIONS)
            plain = gunzip(aes_cbc_decrypt(key, header.body))
            actual = hashlib.md5(plain).digest()
            if actual != header.md5:
                raise FormatError("v1 MD5 mismatch after decryption (wrong password or damaged file)")
        else:
            iterations = V3_ITERATIONS if header.version == 3 else V1_ITERATIONS
            key = pbkdf2_key(password, salt, iterations)
            plain = gunzip(aes_gcm_decrypt(key, header.body, None))
    if header.version == 1 and header.md5 is not None and not header.encrypted:
        actual = hashlib.md5(plain).digest()
        if actual != header.md5:
            raise FormatError("v1 MD5 mismatch (damaged file)")
    return plain


def summarize(document: object) -> str:
    if isinstance(document, dict):
        keys = ", ".join(document.keys())
        return f"JSON object; top-level keys: {keys}"
    if isinstance(document, list):
        return f"JSON array; {len(document)} items"
    return f"JSON {type(document).__name__}"


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Read Novara's data.novadb without the product (read-only).")
    parser.add_argument("database", help="path to data.novadb")
    parser.add_argument("--info", action="store_true", help="print the header and exit")
    parser.add_argument("--password", help="database password (prompted when omitted)")
    parser.add_argument("--security", help="path to security.dat (default: next to the database)")
    parser.add_argument("--out", help="write the decrypted JSON to this path")
    parser.add_argument("--print", dest="print_json", action="store_true",
                        help="print the decrypted JSON to stdout")
    args = parser.parse_args(argv)

    try:
        with open(args.database, "rb") as fh:
            raw = fh.read()
        header = Header(raw)
        if args.info:
            print(header.describe())
            return 0

        security_path = args.security or os.path.join(
            os.path.dirname(os.path.abspath(args.database)), "security.dat")
        password = args.password
        if header.encrypted and not password:
            password = getpass.getpass("database password: ")
        if header.requires_security_file and not os.path.isfile(security_path):
            raise FormatError(f"v{header.version} needs the key salt in security.dat: {security_path}")
        plain = decrypt(header, password, security_path)
        try:
            document = json.loads(plain.decode("utf-8-sig"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            raise FormatError("decrypted payload is not UTF-8 JSON") from exc

        if args.out:
            with open(args.out, "wb") as fh:
                fh.write(plain)
                if not plain.endswith(b"\n"):
                    fh.write(b"\n")
        if args.print_json:
            sys.stdout.buffer.write((json.dumps(document, ensure_ascii=False, indent=2) + "\n").encode("utf-8"))
        if not args.out and not args.print_json:
            print(header.describe())
            print(f"decrypted bytes: {len(plain)}")
            print(summarize(document))
        return 0
    except FormatError as exc:
        sys.stderr.write(f"error: {exc}\n")
        return 1
    except OSError as exc:
        sys.stderr.write(f"error: {exc}\n")
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
