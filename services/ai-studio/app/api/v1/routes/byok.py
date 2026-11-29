"""BYOK credential endpoints (S13) â€” JWT-protected, per-user isolation."""
from __future__ import annotations

import uuid

from fastapi import APIRouter, Depends, HTTPException, Request
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.application.byok_service import ByokError, ByokService
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/byok-keys", tags=["byok"])


class StoreKeyRequest(BaseModel):
    provider: str = Field(min_length=1, max_length=100)
    api_key: str = Field(min_length=8, max_length=500)


class RotateKeyRequest(BaseModel):
    api_key: str = Field(min_length=8, max_length=500)


def _svc(session: AsyncSession = Depends(get_session)) -> ByokService:
    return ByokService(session)


def _err(exc: ByokError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


@router.post("", status_code=201)
async def store_key(
    body: StoreKeyRequest,
    request: Request,
    user: AuthUser = Depends(get_current_user),
    svc: ByokService = Depends(_svc),
):
    """Store (or replace) a provider credential. One active key per user+provider."""
    try:
        view = await svc.store_key(user.user_id, body.provider, body.api_key,
                                   ip=request.client.host if request.client else None)
    except ByokError as exc:
        raise _err(exc) from exc
    return {
        "id": str(view.id), "provider": view.provider,
        "maskedHint": view.masked_hint, "status": view.status,
        "validatedAt": view.validated_at.isoformat() if view.validated_at else None,
    }


@router.get("")
async def list_keys(
    user: AuthUser = Depends(get_current_user),
    svc: ByokService = Depends(_svc),
):
    """List user's keys â€” masked hints only, never plaintext."""
    keys = await svc.list_keys(user.user_id)
    return {
        "keys": [
            {
                "id": str(k.id), "provider": k.provider,
                "maskedHint": k.masked_hint, "status": k.status,
                "validatedAt": k.validated_at.isoformat() if k.validated_at else None,
                "createdAt": k.created_at.isoformat(),
            }
            for k in keys
        ]
    }


@router.delete("/{key_id}", status_code=204)
async def delete_key(
    key_id: uuid.UUID,
    request: Request,
    user: AuthUser = Depends(get_current_user),
    svc: ByokService = Depends(_svc),
):
    try:
        await svc.delete_key(user.user_id, key_id,
                             ip=request.client.host if request.client else None)
    except ByokError as exc:
        raise _err(exc) from exc


@router.post("/{key_id}/validate")
async def validate_key(
    key_id: uuid.UUID,
    request: Request,
    user: AuthUser = Depends(get_current_user),
    svc: ByokService = Depends(_svc),
):
    """Minimal real provider call to verify the credential."""
    try:
        return await svc.validate_key(user.user_id, key_id,
                                      ip=request.client.host if request.client else None)
    except ByokError as exc:
        raise _err(exc) from exc


@router.post("/{key_id}/rotate")
async def rotate_key(
    key_id: uuid.UUID,
    body: RotateKeyRequest,
    request: Request,
    user: AuthUser = Depends(get_current_user),
    svc: ByokService = Depends(_svc),
):
    try:
        view = await svc.rotate_key(user.user_id, key_id, body.api_key,
                                    ip=request.client.host if request.client else None)
    except ByokError as exc:
        raise _err(exc) from exc
    return {
        "id": str(view.id), "provider": view.provider,
        "maskedHint": view.masked_hint, "status": view.status,
    }
