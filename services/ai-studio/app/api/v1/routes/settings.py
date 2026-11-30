"""User AI settings + generation rules + content scores + style profile (S35)."""

from __future__ import annotations

from fastapi import APIRouter, Depends, HTTPException, Query
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.application.scoring_service import ScoringService, StyleProfileService
from app.application.user_settings_service import UserSettingsError, UserSettingsService
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai", tags=["settings"])


def _settings(session: AsyncSession = Depends(get_session)) -> UserSettingsService:
    return UserSettingsService(session)


def _err(exc: UserSettingsError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


class SettingsPatch(BaseModel):
    primary_model: str | None = Field(default=None, max_length=100)
    secondary_model: str | None = Field(default=None, max_length=100)
    fallback_model: str | None = Field(default=None, max_length=100)
    image_model: str | None = Field(default=None, max_length=100)
    preferred_provider: str | None = Field(default=None, max_length=50)
    duplicate_prevention: bool | None = None
    internal_linking: bool | None = None
    auto_publish: bool | None = None
    require_image: bool | None = None
    continuous_learning: bool | None = None
    allow_platform_fallback: bool | None = None
    budgets: dict | None = None
    retention_days: int | None = Field(default=None, ge=1, le=3650)
    fallback_policy: str | None = Field(default=None, pattern="^(same_provider|any_provider|fail)$")


class RuleRequest(BaseModel):
    name: str = Field(min_length=1, max_length=100)
    rule_type: str = Field(
        pattern="^(prompt_prefix|prompt_suffix|param_override|model_preference)$"
    )
    config: dict = Field(default_factory=dict)
    enabled: bool = True


class FeedbackRequest(BaseModel):
    rating: int | None = Field(default=None, ge=1, le=5)
    feedback: str | None = Field(default=None, max_length=2000)


class OptOutRequest(BaseModel):
    opted_out: bool


# ---- settings ----


@router.get("/settings")
async def get_settings(
    user: AuthUser = Depends(get_current_user),
    svc: UserSettingsService = Depends(_settings),
):
    return await svc.get(user.user_id)


@router.patch("/settings")
async def update_settings(
    body: SettingsPatch,
    user: AuthUser = Depends(get_current_user),
    svc: UserSettingsService = Depends(_settings),
):
    try:
        return await svc.update(user.user_id, body.model_dump(exclude_unset=True))
    except UserSettingsError as exc:
        raise _err(exc) from exc


# ---- generation rules ----


@router.get("/settings/rules")
async def list_rules(
    user: AuthUser = Depends(get_current_user),
    svc: UserSettingsService = Depends(_settings),
):
    return {"rules": await svc.list_rules(user.user_id)}


@router.put("/settings/rules/{name}")
async def upsert_rule(
    name: str,
    body: RuleRequest,
    user: AuthUser = Depends(get_current_user),
    svc: UserSettingsService = Depends(_settings),
):
    try:
        return await svc.upsert_rule(user.user_id, name, body.rule_type, body.config, body.enabled)
    except UserSettingsError as exc:
        raise _err(exc) from exc


@router.delete("/settings/rules/{rule_id}", status_code=204)
async def delete_rule(
    rule_id: int,
    user: AuthUser = Depends(get_current_user),
    svc: UserSettingsService = Depends(_settings),
):
    try:
        await svc.delete_rule(user.user_id, rule_id)
    except UserSettingsError as exc:
        raise _err(exc) from exc


# ---- content scores ----


@router.get("/scores")
async def list_scores(
    limit: int = Query(default=20, ge=1, le=100),
    user: AuthUser = Depends(get_current_user),
    session: AsyncSession = Depends(get_session),
):
    return {"scores": await ScoringService(session).list_scores(user.user_id, limit)}


@router.post("/scores/{score_id}/feedback", status_code=204)
async def score_feedback(
    score_id: int,
    body: FeedbackRequest,
    user: AuthUser = Depends(get_current_user),
    session: AsyncSession = Depends(get_session),
):
    await ScoringService(session).feedback(score_id, user.user_id, body.rating, body.feedback)


# ---- style profile ----


@router.get("/style-profile")
async def get_style_profile(
    user: AuthUser = Depends(get_current_user),
    session: AsyncSession = Depends(get_session),
):
    profile = await StyleProfileService(session).get_profile(user.user_id)
    return {"profile": profile}


@router.post("/style-profile/opt-out")
async def style_opt_out(
    body: OptOutRequest,
    user: AuthUser = Depends(get_current_user),
    session: AsyncSession = Depends(get_session),
):
    await StyleProfileService(session).set_opt_out(user.user_id, body.opted_out)
    return {"optedOut": body.opted_out}


@router.delete("/style-profile", status_code=204)
async def style_reset(
    user: AuthUser = Depends(get_current_user),
    session: AsyncSession = Depends(get_session),
):
    await StyleProfileService(session).reset(user.user_id)


# ---- model catalog (Settings > AI Studio dropdowns) ----


@router.get("/models")
async def list_models(
    user: AuthUser = Depends(get_current_user),
    session: AsyncSession = Depends(get_session),
):
    """Platform + user-supplied models grouped by role, for settings dropdowns."""
    platform = (
        (
            await session.execute(
                text(
                    """
                    SELECT m.model_name, m.role, m.context_window, m.priority,
                           p.name AS provider, p.adapter
                    FROM ai_studio.ai_models m
                    JOIN ai_studio.ai_providers p ON p.id = m.provider_id
                    WHERE m.enabled AND p.enabled AND m.visibility = 'platform'
                    ORDER BY m.role, m.priority
                    """
                )
            )
        )
        .mappings()
        .all()
    )
    custom = (
        (
            await session.execute(
                text(
                    """
                    SELECT m.model_name, m.role, m.context_window, m.priority,
                           p.name AS provider, p.adapter
                    FROM ai_studio.user_ai_models m
                    JOIN ai_studio.user_ai_providers p ON p.id = m.user_provider_id
                    WHERE m.user_id = :u AND m.enabled AND p.status = 'active'
                    ORDER BY m.role, m.priority
                    """
                ),
                {"u": user.user_id},
            )
        )
        .mappings()
        .all()
    )

    def _row(r) -> dict:
        return {
            "model": r["model_name"],
            "provider": r["provider"],
            "role": r["role"],
            "contextWindow": r["context_window"],
            "priority": r["priority"],
            "adapter": r["adapter"],
        }

    return {
        "platform": [_row(r) for r in platform],
        "custom": [_row(r) for r in custom],
    }
