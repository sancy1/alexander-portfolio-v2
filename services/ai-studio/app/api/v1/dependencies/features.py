"""Feature-flag dependencies (S44) — config-based rollout gates."""
from __future__ import annotations

from fastapi import Depends, HTTPException

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.core.config import get_settings


def _flag(name: str):
    async def dep(_user: AuthUser = Depends(get_current_user)) -> AuthUser:
        if not getattr(get_settings(), name):
            raise HTTPException(
                status_code=503,
                detail={"code": "FEATURE_DISABLED", "message": f"{name.removeprefix('feature_')} is disabled"},
            )
        return _user

    return dep


require_voice = _flag("feature_voice")
require_images = _flag("feature_images")
require_automation_plans = _flag("feature_automation_plans")
require_assist = _flag("feature_assist")
