"""S13 tests: encryption round-trip, tamper detection, masking, fingerprint."""

from __future__ import annotations

import os

import pytest

os.environ["BYOK_MASTER_KEY"] = "a" * 64  # 32-byte hex test key
os.environ["BYOK_KEY_VERSION"] = "1"

from app.infrastructure import encryption  # noqa: E402
from app.infrastructure.encryption import EncryptionError  # noqa: E402


@pytest.fixture(autouse=True)
def _key():
    os.environ["BYOK_MASTER_KEY"] = "a" * 64
    yield


def test_round_trip():
    secret = "test-secret-value"
    blob = encryption.encrypt(secret)
    assert encryption.decrypt(blob) == secret


def test_tamper_detection():
    blob = encryption.encrypt("secret")
    tampered = encryption.EncryptedBlob(
        ciphertext=blob.ciphertext[:-1] + bytes([blob.ciphertext[-1] ^ 1]),
        nonce=blob.nonce,
        auth_tag=blob.auth_tag,
        key_version=blob.key_version,
    )
    with pytest.raises(EncryptionError):
        encryption.decrypt(tampered)


def test_wrong_key_fails():
    blob = encryption.encrypt("secret")
    os.environ["BYOK_MASTER_KEY"] = "b" * 64
    with pytest.raises(EncryptionError):
        encryption.decrypt(blob)


def test_missing_key_raises():
    os.environ["BYOK_MASTER_KEY"] = ""
    with pytest.raises(EncryptionError):
        encryption.encrypt("x")


def test_bad_key_length_raises():
    os.environ["BYOK_MASTER_KEY"] = "short"
    with pytest.raises(EncryptionError):
        encryption.encrypt("x")


def test_fingerprint_stable_and_not_plaintext():
    fp1 = encryption.fingerprint("sk-abc")
    fp2 = encryption.fingerprint("sk-abc")
    fp3 = encryption.fingerprint("sk-abd")
    assert fp1 == fp2
    assert fp1 != fp3
    assert "sk-abc" not in fp1
    assert len(fp1) == 64


def test_mask_key():
    assert encryption.mask_key("sk-abcdefghijklmnop") == "sk-a...mnop"
    assert encryption.mask_key("short") == "****"


def test_nonce_unique():
    b1 = encryption.encrypt("same")
    b2 = encryption.encrypt("same")
    assert b1.nonce != b2.nonce
    assert b1.ciphertext != b2.ciphertext  # GCM with random nonce -> different ct
