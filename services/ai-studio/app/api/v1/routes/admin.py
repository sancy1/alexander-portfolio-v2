"""Admin endpoints (S16) — platform model kill-switch + catalog management."""

from __future__ import annotations

import uuid
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Query
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.application.admin_catalog_service import AdminCatalogService
from app.application.byok_service import ByokError
from app.application.settings_service import PLATFORM_MODELS_ENABLED, SettingsService
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/admin", tags=["admin"])


def _require_admin(user: AuthUser = Depends(get_current_user)) -> AuthUser:
    if user.user_type != "admin":
        raise HTTPException(status_code=403, detail={"code": "FORBIDDEN", "message": "admin only"})
    return user


def _svc(session: AsyncSession = Depends(get_session)) -> SettingsService:
    return SettingsService(session)


class PlatformModelsRequest(BaseModel):
    enabled: bool


@router.get("/settings/platform-models")
async def get_platform_models(
    _admin: AuthUser = Depends(_require_admin),
    svc: SettingsService = Depends(_svc),
):
    enabled = await svc.get_bool(PLATFORM_MODELS_ENABLED, True)
    return {"platformModelsEnabled": enabled}


@router.put("/settings/platform-models")
async def set_platform_models(
    body: PlatformModelsRequest,
    _admin: AuthUser = Depends(_require_admin),
    svc: SettingsService = Depends(_svc),
):
    """Disable to force 100% BYOK — platform models leave the rotation queue."""
    await svc.set(PLATFORM_MODELS_ENABLED, body.enabled)
    return {"platformModelsEnabled": body.enabled}


# ---------- catalog: providers ----------


def _catalog(session: AsyncSession = Depends(get_session)) -> AdminCatalogService:
    return AdminCatalogService(session)


def _byok_err(exc: ByokError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


class ProviderRequest(BaseModel):
    name: str = Field(min_length=1, max_length=100)
    adapter: str = "openai-compatible"
    base_url: str | None = Field(default=None, max_length=500)


class ProviderPatch(BaseModel):
    adapter: str | None = None
    base_url: str | None = None
    enabled: bool | None = None


@router.get("/providers")
async def list_providers(
    _admin: AuthUser = Depends(_require_admin), svc: AdminCatalogService = Depends(_catalog)
):
    return {
        "providers": [
            {
                "id": str(p.id),
                "name": p.name,
                "adapter": p.adapter,
                "baseUrl": p.base_url,
                "enabled": p.enabled,
            }
            for p in await svc.list_providers()
        ]
    }


@router.post("/providers", status_code=201)
async def create_provider(
    body: ProviderRequest,
    _admin: AuthUser = Depends(_require_admin),
    svc: AdminCatalogService = Depends(_catalog),
):
    try:
        p = await svc.create_provider(body.name, body.adapter, body.base_url)
    except ByokError as exc:
        raise _byok_err(exc) from exc
    return {
        "id": str(p.id),
        "name": p.name,
        "adapter": p.adapter,
        "baseUrl": p.base_url,
        "enabled": p.enabled,
    }


@router.patch("/providers/{provider_id}")
async def update_provider(
    provider_id: uuid.UUID,
    body: ProviderPatch,
    _admin: AuthUser = Depends(_require_admin),
    svc: AdminCatalogService = Depends(_catalog),
):
    try:
        p = await svc.update_provider(provider_id, **body.model_dump(exclude_unset=True))
    except ByokError as exc:
        raise _byok_err(exc) from exc
    return {
        "id": str(p.id),
        "name": p.name,
        "adapter": p.adapter,
        "baseUrl": p.base_url,
        "enabled": p.enabled,
    }


@router.delete("/providers/{provider_id}", status_code=204)
async def delete_provider(
    provider_id: uuid.UUID,
    _admin: AuthUser = Depends(_require_admin),
    svc: AdminCatalogService = Depends(_catalog),
):
    try:
        await svc.delete_provider(provider_id)
    except ByokError as exc:
        raise _byok_err(exc) from exc


# ---------- catalog: models ----------


class ModelRequest(BaseModel):
    provider_id: uuid.UUID
    model_name: str = Field(min_length=1, max_length=200)
    role: str = "primary"
    visibility: str = "platform"  # 'platform' = all users, 'admin' = admin-only
    priority: int = 0
    context_window: int = 8192
    model_kwargs: dict[str, Any] = Field(default_factory=dict)
    input_price_per_1m: float = 0.0
    output_price_per_1m: float = 0.0


class ModelPatch(BaseModel):
    role: str | None = None
    visibility: str | None = None
    priority: int | None = None
    context_window: int | None = None
    model_kwargs: dict[str, Any] | None = None
    enabled: bool | None = None
    input_price_per_1m: float | None = None
    output_price_per_1m: float | None = None


def _model_json(m) -> dict:
    return {
        "id": str(m.id),
        "providerId": str(m.provider_id),
        "provider": m.provider_name,
        "model": m.model_name,
        "role": m.role,
        "visibility": m.visibility,
        "priority": m.priority,
        "contextWindow": m.context_window,
        "modelKwargs": m.model_kwargs,
        "enabled": m.enabled,
    }


@router.get("/models")
async def list_models(
    visibility: str | None = Query(default=None),
    _admin: AuthUser = Depends(_require_admin),
    svc: AdminCatalogService = Depends(_catalog),
):
    return {"models": [_model_json(m) for m in await svc.list_models(visibility)]}


@router.post("/models", status_code=201)
async def create_model(
    body: ModelRequest,
    _admin: AuthUser = Depends(_require_admin),
    svc: AdminCatalogService = Depends(_catalog),
):
    try:
        m = await svc.create_model(
            body.provider_id,
            body.model_name,
            body.role,
            body.visibility,
            body.priority,
            body.context_window,
            body.model_kwargs,
            body.input_price_per_1m,
            body.output_price_per_1m,
        )
    except ByokError as exc:
        raise _byok_err(exc) from exc
    return _model_json(m)


@router.patch("/models/{model_id}")
async def update_model(
    model_id: uuid.UUID,
    body: ModelPatch,
    _admin: AuthUser = Depends(_require_admin),
    svc: AdminCatalogService = Depends(_catalog),
):
    try:
        m = await svc.update_model(model_id, **body.model_dump(exclude_unset=True))
    except ByokError as exc:
        raise _byok_err(exc) from exc
    return _model_json(m)


@router.delete("/models/{model_id}", status_code=204)
async def delete_model(
    model_id: uuid.UUID,
    _admin: AuthUser = Depends(_require_admin),
    svc: AdminCatalogService = Depends(_catalog),
):
    try:
        await svc.delete_model(model_id)
    except ByokError as exc:
        raise _byok_err(exc) from exc


# ---------- prompts (S17) ----------

from app.application.prompt_service import PromptError, PromptService


def _prompts(session: AsyncSession = Depends(get_session)) -> PromptService:
    return PromptService(session)


class PromptVersionRequest(BaseModel):
    template: str = Field(min_length=1)
    variables: list[str] = Field(default_factory=list)


@router.get("/prompts")
async def list_prompts(
    _admin: AuthUser = Depends(_require_admin),
    svc: PromptService = Depends(_prompts),
):
    return {"prompts": await svc.list_prompts()}


@router.post("/prompts/{name}/versions", status_code=201)
async def create_prompt_version(
    name: str,
    body: PromptVersionRequest,
    _admin: AuthUser = Depends(_require_admin),
    svc: PromptService = Depends(_prompts),
):
    try:
        version = await svc.create_version(name, body.template, body.variables)
    except PromptError as exc:
        raise HTTPException(
            status_code=exc.status, detail={"code": exc.code, "message": str(exc)}
        ) from exc
    return {"name": name, "version": version}


# ---------- platform usage / health (S42) ----------


@router.get("/usage")
async def admin_usage(
    days: int = Query(default=30, ge=1, le=365),
    _admin: AuthUser = Depends(_require_admin),
    session: AsyncSession = Depends(get_session),
):
    """Per-user usage/cost + job error rates + provider health (S42)."""
    from sqlalchemy import text as sql_text

    per_user = (
        await session.execute(
            sql_text(
                """
                SELECT user_id,
                       count(*) AS requests,
                       sum(total_tokens) AS tokens,
                       sum(cost_usd) AS cost_usd
                FROM ai_studio.usage_ledger
                WHERE created_at >= now() - (:days || ' days')::interval
                GROUP BY user_id
                ORDER BY cost_usd DESC NULLS LAST
                LIMIT 100
                """
            ),
            {"days": days},
        )
    ).mappings().all()

    job_stats = (
        await session.execute(
            sql_text(
                """
                SELECT status, count(*) AS n
                FROM ai_studio.generation_jobs
                WHERE created_at >= now() - (:days || ' days')::interval
                GROUP BY status
                """
            ),
            {"days": days},
        )
    ).mappings().all()

    provider_health = (
        await session.execute(
            sql_text(
                """
                SELECT p.name AS provider, h.event_type, count(*) AS n,
                       avg(h.latency_ms) AS avg_latency_ms
                FROM ai_studio.provider_health_events h
                JOIN ai_studio.ai_providers p ON p.id = h.provider_id
                WHERE h.created_at >= now() - interval '24 hours'
                GROUP BY p.name, h.event_type
                ORDER BY p.name, h.event_type
                """
            )
        )
    ).mappings().all()

    return {
        "windowDays": days,
        "perUser": [dict(r) for r in per_user],
        "jobStats": [dict(r) for r in job_stats],
        "providerHealth24h": [dict(r) for r in provider_health],
    }
