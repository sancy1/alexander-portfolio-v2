"""User-supplied providers + model groups (free or paid, BYOK-linked)."""

from __future__ import annotations

import base64
import uuid
from dataclasses import dataclass
from datetime import UTC, datetime

import structlog
from sqlalchemy import select
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.byok_service import ByokError
from app.domain.models import AIAuditLog, UserAIModel, UserAIProvider
from app.infrastructure import encryption
from app.infrastructure.providers.openai_compat import OpenAICompatProvider

logger = structlog.get_logger("custom_provider_service")

ALLOWED_ADAPTERS = {"openai-compatible", "fake"}
ALLOWED_ROLES = {"primary", "secondary", "fallback", "image"}


def _check_role(role: str) -> None:
    if role not in ALLOWED_ROLES:
        raise ByokError("INVALID_ROLE", f"role must be one of {sorted(ALLOWED_ROLES)}", 422)


@dataclass
class ProviderView:
    id: uuid.UUID
    name: str
    adapter: str
    base_url: str
    status: str
    has_key: bool
    masked_hint: str | None
    validated_at: datetime | None
    model_count: int = 0


@dataclass
class ModelView:
    id: uuid.UUID
    provider_name: str
    model_name: str
    role: str
    priority: int
    context_window: int
    model_kwargs: dict
    enabled: bool


class CustomProviderService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    # ---------- providers ----------

    async def create_provider(
        self,
        user_id: uuid.UUID,
        name: str,
        base_url: str,
        adapter: str = "openai-compatible",
        api_key: str | None = None,
        ip: str | None = None,
    ) -> ProviderView:
        if adapter not in ALLOWED_ADAPTERS:
            raise ByokError(
                "INVALID_ADAPTER", f"adapter must be one of {sorted(ALLOWED_ADAPTERS)}", 422
            )
        self._check_url(base_url)

        existing = await self._session.execute(
            select(UserAIProvider).where(
                UserAIProvider.user_id == user_id, UserAIProvider.name == name
            )
        )
        if existing.scalar_one_or_none():
            raise ByokError("PROVIDER_EXISTS", f"provider '{name}' already exists", 409)

        row = UserAIProvider(
            user_id=user_id, name=name, adapter=adapter, base_url=base_url.rstrip("/")
        )
        if api_key:
            self._encrypt_key_into(row, api_key)
        self._session.add(row)
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="custom_provider_create",
                resource_type="user_ai_provider",
                resource_id=str(row.id),
                metadata_json={"name": name, "base_url": base_url},
                ip_address=ip,
            )
        )
        await self._session.commit()
        await self._session.refresh(row)
        return self._provider_view(row, 0)

    async def list_providers(self, user_id: uuid.UUID) -> list[ProviderView]:
        result = await self._session.execute(
            select(UserAIProvider)
            .where(UserAIProvider.user_id == user_id)
            .order_by(UserAIProvider.created_at.desc())
        )
        providers = list(result.scalars().all())
        counts = await self._model_counts(user_id)
        return [self._provider_view(p, counts.get(p.id, 0)) for p in providers]

    async def delete_provider(
        self, user_id: uuid.UUID, provider_id: uuid.UUID, ip: str | None = None
    ) -> None:
        row = await self._get_provider(user_id, provider_id)
        await self._session.delete(row)  # cascades to user_ai_models
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="custom_provider_delete",
                resource_type="user_ai_provider",
                resource_id=str(provider_id),
                ip_address=ip,
            )
        )
        await self._session.commit()

    async def set_key(
        self, user_id: uuid.UUID, provider_id: uuid.UUID, api_key: str, ip: str | None = None
    ) -> ProviderView:
        row = await self._get_provider(user_id, provider_id)
        self._encrypt_key_into(row, api_key)
        row.validated_at = None
        row.updated_at = datetime.now(UTC)
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="custom_provider_key_set",
                resource_type="user_ai_provider",
                resource_id=str(provider_id),
                ip_address=ip,
            )
        )
        await self._session.commit()
        await self._session.refresh(row)
        return self._provider_view(row, 0)

    async def validate_provider(
        self, user_id: uuid.UUID, provider_id: uuid.UUID, ip: str | None = None
    ) -> dict:
        row = await self._get_provider(user_id, provider_id)
        key = self._decrypt_key(row)
        if not key:
            raise ByokError("NO_KEY", "provider has no API key configured", 422)
        provider = OpenAICompatProvider(base_url=row.base_url, api_key=key)
        ok = await provider.validate_credentials(key)
        if not ok:
            raise ByokError("BYOK_KEY_INVALID", "provider rejected the credential", 422)
        row.validated_at = datetime.now(UTC)
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="custom_provider_validate",
                resource_type="user_ai_provider",
                resource_id=str(provider_id),
                ip_address=ip,
            )
        )
        await self._session.commit()
        return {"valid": True, "provider": row.name}

    async def get_key_for_generation(self, user_id: uuid.UUID, provider_name: str) -> str | None:
        """Internal: decrypt key for router use. Never logged."""
        result = await self._session.execute(
            select(UserAIProvider).where(
                UserAIProvider.user_id == user_id,
                UserAIProvider.name == provider_name,
                UserAIProvider.status == "active",
            )
        )
        row = result.scalar_one_or_none()
        return self._decrypt_key(row) if row else None

    # ---------- models ----------

    async def add_model(
        self,
        user_id: uuid.UUID,
        provider_id: uuid.UUID,
        model_name: str,
        role: str = "primary",
        priority: int = 0,
        context_window: int = 8192,
        model_kwargs: dict | None = None,
    ) -> ModelView:
        _check_role(role)
        provider = await self._get_provider(user_id, provider_id)
        existing = await self._session.execute(
            select(UserAIModel).where(
                UserAIModel.user_provider_id == provider.id,
                UserAIModel.model_name == model_name,
            )
        )
        if existing.scalar_one_or_none():
            raise ByokError("MODEL_EXISTS", f"model '{model_name}' already on this provider", 409)

        row = UserAIModel(
            user_id=user_id,
            user_provider_id=provider.id,
            model_name=model_name,
            role=role,
            priority=priority,
            context_window=context_window,
            model_kwargs=model_kwargs or {},
        )
        self._session.add(row)
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="custom_model_add",
                resource_type="user_ai_model",
                resource_id=str(row.id),
                metadata_json={"provider": provider.name, "model": model_name, "role": role},
            )
        )
        await self._session.commit()
        await self._session.refresh(row)
        return self._model_view(row, provider.name)

    async def list_models(self, user_id: uuid.UUID, role: str | None = None) -> list[ModelView]:
        q = (
            select(UserAIModel, UserAIProvider.name)
            .join(UserAIProvider, UserAIProvider.id == UserAIModel.user_provider_id)
            .where(UserAIModel.user_id == user_id)
            .order_by(UserAIModel.priority)
        )
        if role:
            q = q.where(UserAIModel.role == role)
        result = await self._session.execute(q)
        return [self._model_view(m, pname) for m, pname in result.all()]

    async def update_model(self, user_id: uuid.UUID, model_id: uuid.UUID, **fields) -> ModelView:
        row, pname = await self._get_model(user_id, model_id)
        for k in ("role", "priority", "context_window", "model_kwargs", "enabled"):
            if k in fields and fields[k] is not None:
                if k == "role":
                    _check_role(fields[k])
                setattr(row, k, fields[k])
        row.updated_at = datetime.now(UTC)
        await self._session.commit()
        await self._session.refresh(row)
        return self._model_view(row, pname)

    async def delete_model(
        self, user_id: uuid.UUID, model_id: uuid.UUID, ip: str | None = None
    ) -> None:
        row, _ = await self._get_model(user_id, model_id)
        await self._session.delete(row)
        self._session.add(
            AIAuditLog(
                user_id=user_id,
                action="custom_model_delete",
                resource_type="user_ai_model",
                resource_id=str(model_id),
                ip_address=ip,
            )
        )
        await self._session.commit()

    # ---------- internals ----------

    async def _get_provider(self, user_id: uuid.UUID, provider_id: uuid.UUID) -> UserAIProvider:
        result = await self._session.execute(
            select(UserAIProvider).where(
                UserAIProvider.id == provider_id,
                UserAIProvider.user_id == user_id,
            )
        )
        row = result.scalar_one_or_none()
        if not row:
            raise ByokError("PROVIDER_NOT_FOUND", "provider not found", 404)
        return row

    async def _get_model(self, user_id: uuid.UUID, model_id: uuid.UUID) -> tuple[UserAIModel, str]:
        result = await self._session.execute(
            select(UserAIModel, UserAIProvider.name)
            .join(UserAIProvider, UserAIProvider.id == UserAIModel.user_provider_id)
            .where(UserAIModel.id == model_id, UserAIModel.user_id == user_id)
        )
        pair = result.first()
        if not pair:
            raise ByokError("MODEL_NOT_FOUND", "model not found", 404)
        return pair[0], pair[1]

    async def _model_counts(self, user_id: uuid.UUID) -> dict[uuid.UUID, int]:
        from sqlalchemy import func

        result = await self._session.execute(
            select(UserAIModel.user_provider_id, func.count())
            .where(UserAIModel.user_id == user_id)
            .group_by(UserAIModel.user_provider_id)
        )
        return {pid: cnt for pid, cnt in result.all()}

    @staticmethod
    def _check_url(url: str) -> None:
        from app.core.ssrf import SsrfError, resolve_and_check

        try:
            resolve_and_check(url)  # DNS-resolved: blocks hostnames -> private IPs
        except SsrfError as exc:
            raise ByokError("UNSAFE_URL", str(exc), 422) from exc

    @staticmethod
    def _encrypt_key_into(row: UserAIProvider, api_key: str) -> None:
        blob = encryption.encrypt(api_key)
        row.ciphertext = base64.b64encode(blob.ciphertext).decode()
        row.nonce = base64.b64encode(blob.nonce).decode()
        row.auth_tag = base64.b64encode(blob.auth_tag).decode()
        row.key_version = blob.key_version
        row.key_fingerprint = encryption.fingerprint(api_key)
        row.masked_hint = encryption.mask_key(api_key)
        row.status = "active"

    @staticmethod
    def _decrypt_key(row: UserAIProvider | None) -> str | None:
        if not row or not row.ciphertext:
            return None
        blob = encryption.EncryptedBlob(
            ciphertext=base64.b64decode(row.ciphertext),
            nonce=base64.b64decode(row.nonce or ""),
            auth_tag=base64.b64decode(row.auth_tag or ""),
            key_version=row.key_version or 1,
        )
        return encryption.decrypt(blob)

    @staticmethod
    def _provider_view(row: UserAIProvider, model_count: int) -> ProviderView:
        return ProviderView(
            id=row.id,
            name=row.name,
            adapter=row.adapter,
            base_url=row.base_url,
            status=row.status,
            has_key=bool(row.ciphertext),
            masked_hint=row.masked_hint,
            validated_at=row.validated_at,
            model_count=model_count,
        )

    @staticmethod
    def _model_view(row: UserAIModel, provider_name: str) -> ModelView:
        return ModelView(
            id=row.id,
            provider_name=provider_name,
            model_name=row.model_name,
            role=row.role,
            priority=row.priority,
            context_window=row.context_window,
            model_kwargs=row.model_kwargs or {},
            enabled=row.enabled,
        )
