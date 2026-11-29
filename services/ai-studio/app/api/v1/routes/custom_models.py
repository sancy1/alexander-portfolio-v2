"""User-supplied providers + model groups (free/paid, BYOK-linked)."""
from __future__ import annotations

import uuid
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Request
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.application.byok_service import ByokError
from app.application.custom_provider_service import CustomProviderService
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai", tags=["custom-models"])


def _svc(session: AsyncSession = Depends(get_session)) -> CustomProviderService:
    return CustomProviderService(session)


def _err(exc: ByokError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


def _ip(request: Request) -> str | None:
    return request.client.host if request.client else None


# ---------- providers ----------

class CreateProviderRequest(BaseModel):
    name: str = Field(min_length=1, max_length=100)
    base_url: str = Field(min_length=8, max_length=500)
    adapter: str = "openai-compatible"
    api_key: str | None = Field(default=None, min_length=8, max_length=500)


class SetKeyRequest(BaseModel):
    api_key: str = Field(min_length=8, max_length=500)


@router.post("/custom-providers", status_code=201)
async def create_provider(body: CreateProviderRequest, request: Request,
                          user: AuthUser = Depends(get_current_user),
                          svc: CustomProviderService = Depends(_svc)):
    try:
        v = await svc.create_provider(user.user_id, body.name, body.base_url,
                                      body.adapter, body.api_key, _ip(request))
    except ByokError as exc:
        raise _err(exc) from exc
    return _provider_json(v)


@router.get("/custom-providers")
async def list_providers(user: AuthUser = Depends(get_current_user),
                         svc: CustomProviderService = Depends(_svc)):
    return {"providers": [_provider_json(v) for v in await svc.list_providers(user.user_id)]}


@router.delete("/custom-providers/{provider_id}", status_code=204)
async def delete_provider(provider_id: uuid.UUID, request: Request,
                          user: AuthUser = Depends(get_current_user),
                          svc: CustomProviderService = Depends(_svc)):
    try:
        await svc.delete_provider(user.user_id, provider_id, _ip(request))
    except ByokError as exc:
        raise _err(exc) from exc


@router.post("/custom-providers/{provider_id}/key")
async def set_provider_key(provider_id: uuid.UUID, body: SetKeyRequest, request: Request,
                           user: AuthUser = Depends(get_current_user),
                           svc: CustomProviderService = Depends(_svc)):
    try:
        v = await svc.set_key(user.user_id, provider_id, body.api_key, _ip(request))
    except ByokError as exc:
        raise _err(exc) from exc
    return _provider_json(v)


@router.post("/custom-providers/{provider_id}/validate")
async def validate_provider(provider_id: uuid.UUID, request: Request,
                            user: AuthUser = Depends(get_current_user),
                            svc: CustomProviderService = Depends(_svc)):
    try:
        return await svc.validate_provider(user.user_id, provider_id, _ip(request))
    except ByokError as exc:
        raise _err(exc) from exc


# ---------- models ----------

class AddModelRequest(BaseModel):
    provider_id: uuid.UUID
    model_name: str = Field(min_length=1, max_length=200)
    role: str = "primary"
    priority: int = 0
    context_window: int = 8192
    model_kwargs: dict[str, Any] = Field(default_factory=dict)


class UpdateModelRequest(BaseModel):
    role: str | None = None
    priority: int | None = None
    context_window: int | None = None
    model_kwargs: dict[str, Any] | None = None
    enabled: bool | None = None


@router.post("/custom-models", status_code=201)
async def add_model(body: AddModelRequest, request: Request,
                    user: AuthUser = Depends(get_current_user),
                    svc: CustomProviderService = Depends(_svc)):
    try:
        v = await svc.add_model(user.user_id, body.provider_id, body.model_name,
                                body.role, body.priority, body.context_window,
                                body.model_kwargs)
    except ByokError as exc:
        raise _err(exc) from exc
    return _model_json(v)


@router.get("/custom-models")
async def list_models(role: str | None = None,
                      user: AuthUser = Depends(get_current_user),
                      svc: CustomProviderService = Depends(_svc)):
    return {"models": [_model_json(v) for v in await svc.list_models(user.user_id, role)]}


@router.patch("/custom-models/{model_id}")
async def update_model(model_id: uuid.UUID, body: UpdateModelRequest,
                       user: AuthUser = Depends(get_current_user),
                       svc: CustomProviderService = Depends(_svc)):
    try:
        v = await svc.update_model(user.user_id, model_id, **body.model_dump(exclude_unset=True))
    except ByokError as exc:
        raise _err(exc) from exc
    return _model_json(v)


@router.delete("/custom-models/{model_id}", status_code=204)
async def delete_model(model_id: uuid.UUID, request: Request,
                       user: AuthUser = Depends(get_current_user),
                       svc: CustomProviderService = Depends(_svc)):
    try:
        await svc.delete_model(user.user_id, model_id, _ip(request))
    except ByokError as exc:
        raise _err(exc) from exc


def _provider_json(v) -> dict:
    return {
        "id": str(v.id), "name": v.name, "adapter": v.adapter,
        "baseUrl": v.base_url, "status": v.status, "hasKey": v.has_key,
        "maskedHint": v.masked_hint,
        "validatedAt": v.validated_at.isoformat() if v.validated_at else None,
        "modelCount": v.model_count,
    }


def _model_json(v) -> dict:
    return {
        "id": str(v.id), "provider": v.provider_name, "model": v.model_name,
        "role": v.role, "priority": v.priority, "contextWindow": v.context_window,
        "modelKwargs": v.model_kwargs, "enabled": v.enabled,
    }
