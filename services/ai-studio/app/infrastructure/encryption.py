"""Envelope encryption for BYOK credentials (S13).

AES-256-GCM with a master key from env (BYOK_MASTER_KEY, 64-hex or base64).
Per-record: random 96-bit nonce, 16-byte auth tag. key_fingerprint =
SHA-256 of the plaintext key (for equality checks without storing plaintext).
key_version tracks master-key rotation.
"""
from __future__ import annotations

import base64
import hashlib
import os
import secrets
from dataclasses import dataclass

from cryptography.hazmat.primitives.ciphers.aead import AESGCM


class EncryptionError(Exception):
    pass


@dataclass
class EncryptedBlob:
    ciphertext: bytes
    nonce: bytes
    auth_tag: bytes
    key_version: int


def _load_master_key() -> tuple[bytes, int]:
    """Return (key_bytes, version). Version from BYOK_KEY_VERSION env (default 1)."""
    raw = os.environ.get("BYOK_MASTER_KEY", "")
    if not raw:
        raise EncryptionError("BYOK_MASTER_KEY not configured")
    try:
        key = bytes.fromhex(raw)
    except ValueError:
        try:
            key = base64.b64decode(raw)
        except Exception as exc:
            raise EncryptionError("BYOK_MASTER_KEY must be 64-hex or base64") from exc
    if len(key) != 32:
        raise EncryptionError("BYOK_MASTER_KEY must decode to 32 bytes (AES-256)")
    version = int(os.environ.get("BYOK_KEY_VERSION", "1"))
    return key, version


def encrypt(plaintext: str) -> EncryptedBlob:
    key, version = _load_master_key()
    nonce = secrets.token_bytes(12)
    aesgcm = AESGCM(key)
    # AESGCM.encrypt returns ciphertext||tag concatenated; split for storage
    ct_and_tag = aesgcm.encrypt(nonce, plaintext.encode("utf-8"), None)
    ciphertext, auth_tag = ct_and_tag[:-16], ct_and_tag[-16:]
    return EncryptedBlob(ciphertext=ciphertext, nonce=nonce,
                         auth_tag=auth_tag, key_version=version)


def decrypt(blob: EncryptedBlob) -> str:
    key, _ = _load_master_key()
    aesgcm = AESGCM(key)
    try:
        pt = aesgcm.decrypt(blob.nonce, blob.ciphertext + blob.auth_tag, None)
    except Exception as exc:
        raise EncryptionError("decryption failed — tampered or wrong key") from exc
    return pt.decode("utf-8")


def fingerprint(plaintext: str) -> str:
    """Stable fingerprint for equality checks — never reversible."""
    return hashlib.sha256(plaintext.encode("utf-8")).hexdigest()


def mask_key(plaintext: str) -> str:
    """Display mask: first 4 + last 4 chars, e.g. sk-...wxyz."""
    if len(plaintext) <= 8:
        return "****"
    return f"{plaintext[:4]}...{plaintext[-4:]}"
