"""Fernet envelope encryption for stored provider API keys."""
from __future__ import annotations

from cryptography.fernet import Fernet, InvalidToken

from app.core.config import get_settings

_fernet: Fernet | None = None


def _get_fernet() -> Fernet:
    global _fernet
    if _fernet is None:
        key = get_settings().provider_key_master_key
        if not key:
            raise RuntimeError("PROVIDER_KEY_MASTER_KEY is not configured")
        _fernet = Fernet(key.encode() if isinstance(key, str) else key)
    return _fernet


def encrypt_secret(plaintext: str) -> str:
    return _get_fernet().encrypt(plaintext.encode()).decode()


def decrypt_secret(token: str) -> str:
    try:
        return _get_fernet().decrypt(token.encode()).decode()
    except InvalidToken as exc:
        raise RuntimeError("failed to decrypt provider credential") from exc


def mask_hint(api_key: str) -> str:
    """Last 4 chars only — safe to display."""
    if len(api_key) <= 8:
        return "****"
    return "****" + api_key[-4:]
