"""Admin endpoints (S16) — platform model kill-switch and settings."""
from __future__ import annotations

from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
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
