"""Admin-managed platform providers + models (S16).

Admins can publish models to the shared catalogue (visibility='platform')
or keep them admin-only (visibility='admin'). Platform provider credentials
come from env (OPENAI_API_KEY etc.) — never stored per-request.
"""

from __future__ import annotations

import uuid
from dataclasses import dataclass

from sqlalchemy import select
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.byok_service import ByokError
from app.domain.models import AIModel, AIProvider

ALLOWED_ADAPTERS = {"openai-compatible", "anthropic", "fake"}
ALLOWED_VISIBILITY = {"platform", "admin"}
ALLOWED_ROLES = {"primary", "secondary", "fallback", "image"}


@dataclass
class ProviderDTO:
    id: uuid.UUID
    name: str
    adapter: str
    base_url: str | None
    enabled: bool


@dataclass
class ModelDTO:
    id: uuid.UUID
    provider_id: uuid.UUID
    provider_name: str
    model_name: str
    role: str
    visibility: str
    priority: int
    context_window: int
    model_kwargs: dict
    enabled: bool


class AdminCatalogService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    # ---------- providers ----------

    async def list_providers(self) -> list[ProviderDTO]:
        rows = (await self._session.execute(select(AIProvider))).scalars().all()
        return [ProviderDTO(p.id, p.name, p.adapter, p.base_url, p.enabled) for p in rows]

    async def create_provider(
        self, name: str, adapter: str, base_url: str | None = None
    ) -> ProviderDTO:
        self._check_adapter(adapter)
        if await self._provider_by_name(name):
            raise ByokError("PROVIDER_EXISTS", f"provider '{name}' exists", 409)
        row = AIProvider(name=name, adapter=adapter, base_url=base_url, enabled=True)
        self._session.add(row)
        await self._session.commit()
        await self._session.refresh(row)
        return ProviderDTO(row.id, row.name, row.adapter, row.base_url, row.enabled)

    async def update_provider(self, provider_id: uuid.UUID, **fields) -> ProviderDTO:
        row = await self._get_provider(provider_id)
        for k in ("adapter", "base_url", "enabled"):
            if k in fields and fields[k] is not None:
                if k == "adapter":
                    self._check_adapter(fields[k])
                setattr(row, k, fields[k])
        await self._session.commit()
        await self._session.refresh(row)
        return ProviderDTO(row.id, row.name, row.adapter, row.base_url, row.enabled)

    async def delete_provider(self, provider_id: uuid.UUID) -> None:
        row = await self._get_provider(provider_id)
        await self._session.delete(row)  # cascades ai_models
        await self._session.commit()

    # ---------- models ----------

    async def list_models(self, visibility: str | None = None) -> list[ModelDTO]:
        q = select(AIModel, AIProvider.name).join(AIProvider, AIProvider.id == AIModel.provider_id)
        if visibility:
            q = q.where(AIModel.visibility == visibility)
        rows = (await self._session.execute(q)).all()
        return [
            ModelDTO(
                m.id,
                m.provider_id,
                pname,
                m.model_name,
                m.role,
                getattr(m, "visibility", "platform"),
                m.priority,
                m.context_window,
                m.model_kwargs or {},
                m.enabled,
            )
            for m, pname in rows
        ]

    async def create_model(
        self,
        provider_id: uuid.UUID,
        model_name: str,
        role: str = "primary",
        visibility: str = "platform",
        priority: int = 0,
        context_window: int = 8192,
        model_kwargs: dict | None = None,
        input_price: float = 0.0,
        output_price: float = 0.0,
    ) -> ModelDTO:
        provider = await self._get_provider(provider_id)
        self._check_visibility(visibility)
        self._check_role(role)
        existing = await self._session.execute(
            select(AIModel).where(
                AIModel.provider_id == provider_id, AIModel.model_name == model_name
            )
        )
        if existing.scalar_one_or_none():
            raise ByokError("MODEL_EXISTS", f"model '{model_name}' exists on provider", 409)
        row = AIModel(
            provider_id=provider_id,
            model_name=model_name,
            role=role,
            visibility=visibility,
            priority=priority,
            context_window=context_window,
            model_kwargs=model_kwargs or {},
            input_price_per_1m=input_price,
            output_price_per_1m=output_price,
            enabled=True,
        )
        self._session.add(row)
        await self._session.commit()
        await self._session.refresh(row)
        return ModelDTO(
            row.id,
            row.provider_id,
            provider.name,
            row.model_name,
            row.role,
            row.visibility,
            row.priority,
            row.context_window,
            row.model_kwargs or {},
            row.enabled,
        )

    async def update_model(self, model_id: uuid.UUID, **fields) -> ModelDTO:
        result = await self._session.execute(
            select(AIModel, AIProvider.name)
            .join(AIProvider, AIProvider.id == AIModel.provider_id)
            .where(AIModel.id == model_id)
        )
        pair = result.first()
        if not pair:
            raise ByokError("MODEL_NOT_FOUND", "model not found", 404)
        row, pname = pair
        for k in (
            "role",
            "visibility",
            "priority",
            "context_window",
            "model_kwargs",
            "enabled",
            "input_price_per_1m",
            "output_price_per_1m",
        ):
            if k in fields and fields[k] is not None:
                if k == "visibility":
                    self._check_visibility(fields[k])
                if k == "role":
                    self._check_role(fields[k])
                setattr(row, k, fields[k])
        await self._session.commit()
        await self._session.refresh(row)
        return ModelDTO(
            row.id,
            row.provider_id,
            pname,
            row.model_name,
            row.role,
            row.visibility,
            row.priority,
            row.context_window,
            row.model_kwargs or {},
            row.enabled,
        )

    async def delete_model(self, model_id: uuid.UUID) -> None:
        row = await self._session.get(AIModel, model_id)
        if not row:
            raise ByokError("MODEL_NOT_FOUND", "model not found", 404)
        await self._session.delete(row)
        await self._session.commit()

    # ---------- internals ----------

    async def _provider_by_name(self, name: str) -> AIProvider | None:
        return (
            await self._session.execute(select(AIProvider).where(AIProvider.name == name))
        ).scalar_one_or_none()

    async def _get_provider(self, provider_id: uuid.UUID) -> AIProvider:
        row = await self._session.get(AIProvider, provider_id)
        if not row:
            raise ByokError("PROVIDER_NOT_FOUND", "provider not found", 404)
        return row

    @staticmethod
    def _check_adapter(adapter: str) -> None:
        if adapter not in ALLOWED_ADAPTERS:
            raise ByokError(
                "INVALID_ADAPTER", f"adapter must be one of {sorted(ALLOWED_ADAPTERS)}", 422
            )

    @staticmethod
    def _check_visibility(visibility: str) -> None:
        if visibility not in ALLOWED_VISIBILITY:
            raise ByokError(
                "INVALID_VISIBILITY", f"visibility must be one of {sorted(ALLOWED_VISIBILITY)}", 422
            )

    @staticmethod
    def _check_role(role: str) -> None:
        if role not in ALLOWED_ROLES:
            raise ByokError("INVALID_ROLE", f"role must be one of {sorted(ALLOWED_ROLES)}", 422)
