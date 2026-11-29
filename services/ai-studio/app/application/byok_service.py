"""BYOK credential service (S13) — encrypt/store/validate/rotate provider keys."""

from __future__ import annotations

import base64
import uuid
from dataclasses import dataclass
from datetime import UTC, datetime

import structlog
from sqlalchemy import select
from sqlalchemy.ext.asyncio import AsyncSession

from app.domain.models import AIAuditLog, AIProvider, UserProviderKey
from app.infrastructure import encryption
from app.infrastructure.providers.anthropic import AnthropicProvider
from app.infrastructure.providers.openai_compat import OpenAICompatProvider

logger = structlog.get_logger("byok_service")


class ByokError(Exception):
    def __init__(self, code: str, message: str, status: int = 400):
        super().__init__(message)
        self.code = code
        self.status = status


@dataclass
class KeyView:
    id: uuid.UUID
    provider: str
    masked_hint: str
    status: str
    validated_at: datetime | None
    created_at: datetime


class ByokService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def _provider_by_name(self, name: str) -> AIProvider:
        result = await self._session.execute(select(AIProvider).where(AIProvider.name == name))
        provider = result.scalar_one_or_none()
        if not provider:
            raise ByokError("PROVIDER_NOT_FOUND", f"unknown provider '{name}'", 404)
        return provider

    async def store_key(
        self, user_id: uuid.UUID, provider_name: str, plaintext_key: str, ip: str | None = None
    ) -> KeyView:
        """Encrypt + upsert one active credential per user+provider."""
        provider = await self._provider_by_name(provider_name)

        blob = encryption.encrypt(plaintext_key)
        fp = encryption.fingerprint(plaintext_key)
        hint = encryption.mask_key(plaintext_key)

        # Upsert: one active key per user+provider
        existing = await self._session.execute(
            select(UserProviderKey).where(
                UserProviderKey.user_id == user_id,
                UserProviderKey.provider_id == provider.id,
            )
        )
        row = existing.scalar_one_or_none()
        now = datetime.now(UTC)
        if row:
            row.ciphertext = base64.b64encode(blob.ciphertext).decode()
            row.nonce = base64.b64encode(blob.nonce).decode()
            row.auth_tag = base64.b64encode(blob.auth_tag).decode()
            row.key_version = blob.key_version
            row.key_fingerprint = fp
            row.masked_hint = hint
            row.status = "active"
            row.updated_at = now
        else:
            row = UserProviderKey(
                user_id=user_id,
                provider_id=provider.id,
                ciphertext=base64.b64encode(blob.ciphertext).decode(),
                nonce=base64.b64encode(blob.nonce).decode(),
                auth_tag=base64.b64encode(blob.auth_tag).decode(),
                key_version=blob.key_version,
                key_fingerprint=fp,
                masked_hint=hint,
                status="active",
            )
            self._session.add(row)

        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="byok_key_upsert",
                resource_type="user_provider_key",
                resource_id=str(row.id),
                metadata_json={"provider": provider_name},
                ip_address=ip,
            )
        )
        await self._session.commit()
        await self._session.refresh(row)
        return self._to_view(row, provider.name)

    async def list_keys(self, user_id: uuid.UUID) -> list[KeyView]:
        result = await self._session.execute(
            select(UserProviderKey, AIProvider.name)
            .join(AIProvider, AIProvider.id == UserProviderKey.provider_id)
            .where(UserProviderKey.user_id == user_id)
            .order_by(UserProviderKey.created_at.desc())
        )
        return [self._to_view(k, pname) for k, pname in result.all()]

    async def delete_key(
        self, user_id: uuid.UUID, key_id: uuid.UUID, ip: str | None = None
    ) -> None:
        result = await self._session.execute(
            select(UserProviderKey).where(
                UserProviderKey.id == key_id,
                UserProviderKey.user_id == user_id,  # cross-user denied by query
            )
        )
        row = result.scalar_one_or_none()
        if not row:
            raise ByokError("KEY_NOT_FOUND", "key not found", 404)
        await self._session.delete(row)
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="byok_key_delete",
                resource_type="user_provider_key",
                resource_id=str(key_id),
                ip_address=ip,
            )
        )
        await self._session.commit()

    async def validate_key(
        self, user_id: uuid.UUID, key_id: uuid.UUID, ip: str | None = None
    ) -> dict:
        """Minimal real provider call; failure -> BYOK_KEY_INVALID."""
        row, provider = await self._get_owned(user_id, key_id)
        plaintext = self._decrypt_row(row)

        ok = await self._call_provider_validate(provider.adapter, provider.base_url, plaintext)
        if not ok:
            raise ByokError("BYOK_KEY_INVALID", "provider rejected the credential", 422)

        row.validated_at = datetime.now(UTC)
        row.status = "active"
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="byok_key_validate",
                resource_type="user_provider_key",
                resource_id=str(key_id),
                ip_address=ip,
            )
        )
        await self._session.commit()
        return {"valid": True, "provider": provider.name}

    async def rotate_key(
        self, user_id: uuid.UUID, key_id: uuid.UUID, new_plaintext: str, ip: str | None = None
    ) -> KeyView:
        """Replace ciphertext; old material purged immediately (24h grace deferred to cleanup worker)."""
        row, provider = await self._get_owned(user_id, key_id)
        blob = encryption.encrypt(new_plaintext)
        row.ciphertext = base64.b64encode(blob.ciphertext).decode()
        row.nonce = base64.b64encode(blob.nonce).decode()
        row.auth_tag = base64.b64encode(blob.auth_tag).decode()
        row.key_version = blob.key_version
        row.key_fingerprint = encryption.fingerprint(new_plaintext)
        row.masked_hint = encryption.mask_key(new_plaintext)
        row.status = "active"
        row.updated_at = datetime.now(UTC)
        row.validated_at = None  # force re-validation
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="byok_key_rotate",
                resource_type="user_provider_key",
                resource_id=str(key_id),
                ip_address=ip,
            )
        )
        await self._session.commit()
        await self._session.refresh(row)
        return self._to_view(row, provider.name)

    async def get_decrypted_for_user(self, user_id: uuid.UUID, provider_name: str) -> str | None:
        """Internal use: fetch plaintext key for generation calls."""
        result = await self._session.execute(
            select(UserProviderKey, AIProvider.name)
            .join(AIProvider, AIProvider.id == UserProviderKey.provider_id)
            .where(
                UserProviderKey.user_id == user_id,
                AIProvider.name == provider_name,
                UserProviderKey.status == "active",
            )
        )
        pair = result.first()
        if not pair:
            return None
        row, _ = pair
        row.last_used_at = datetime.now(UTC)
        await self._session.commit()
        return self._decrypt_row(row)

    async def _get_owned(
        self, user_id: uuid.UUID, key_id: uuid.UUID
    ) -> tuple[UserProviderKey, AIProvider]:
        result = await self._session.execute(
            select(UserProviderKey, AIProvider)
            .join(AIProvider, AIProvider.id == UserProviderKey.provider_id)
            .where(UserProviderKey.id == key_id, UserProviderKey.user_id == user_id)
        )
        pair = result.first()
        if not pair:
            raise ByokError("KEY_NOT_FOUND", "key not found", 404)
        return pair[0], pair[1]

    def _decrypt_row(self, row: UserProviderKey) -> str:
        blob = encryption.EncryptedBlob(
            ciphertext=base64.b64decode(row.ciphertext),
            nonce=base64.b64decode(row.nonce),
            auth_tag=base64.b64decode(row.auth_tag),
            key_version=row.key_version,
        )
        return encryption.decrypt(blob)

    async def _call_provider_validate(
        self, adapter: str, base_url: str | None, api_key: str
    ) -> bool:
        try:
            if adapter == "anthropic":
                provider = AnthropicProvider(api_key=api_key)
            else:
                provider = OpenAICompatProvider(
                    base_url=base_url or "https://api.openai.com/v1", api_key=api_key
                )
            return await provider.validate_credentials(api_key)
        except Exception as exc:  # noqa: BLE001
            logger.warning("byok validation call failed", error=str(exc)[:200])
            return False

    @staticmethod
    def _to_view(row: UserProviderKey, provider_name: str) -> KeyView:
        return KeyView(
            id=row.id,
            provider=provider_name,
            masked_hint=row.masked_hint,
            status=row.status,
            validated_at=row.validated_at,
            created_at=row.created_at,
        )
