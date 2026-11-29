"""Automation schedule endpoints (S19) — CRUD for recurring generation jobs."""

from __future__ import annotations

import uuid

from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.application.automation_service import AutomationService
from app.application.job_service import JobError
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/automations", tags=["automations"])


def _svc(session: AsyncSession = Depends(get_session)) -> AutomationService:
    return AutomationService(session)


class CreateScheduleRequest(BaseModel):
    name: str = Field(min_length=1, max_length=200)
    kind: str = Field(default="ai", pattern="^(ai|blog)$")
    prompt: str = Field(default="", max_length=50_000)
    role: str = Field(default="primary", pattern="^(primary|secondary|fallback)$")
    interval_seconds: int = Field(default=86400, ge=300)
    title: str | None = Field(default=None, max_length=300)
    body_markdown: str | None = Field(default=None, max_length=200_000)
    excerpt: str | None = Field(default=None, max_length=2000)


class UpdateScheduleRequest(BaseModel):
    name: str | None = Field(default=None, max_length=200)
    prompt: str | None = Field(default=None, max_length=50_000)
    role: str | None = None
    interval_seconds: int | None = Field(default=None, ge=300)
    enabled: bool | None = None
    title: str | None = Field(default=None, max_length=300)
    body_markdown: str | None = Field(default=None, max_length=200_000)
    excerpt: str | None = Field(default=None, max_length=2000)


def _json(v) -> dict:
    return {
        "id": str(v.id),
        "name": v.name,
        "kind": v.kind,
        "prompt": v.prompt,
        "role": v.role,
        "title": v.title,
        "excerpt": v.excerpt,
        "intervalSeconds": v.interval_seconds,
        "enabled": v.enabled,
        "lastRunAt": v.last_run_at.isoformat() if v.last_run_at else None,
        "nextRunAt": v.next_run_at.isoformat() if v.next_run_at else None,
        "createdAt": v.created_at.isoformat() if v.created_at else None,
    }


def _err(exc: JobError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


@router.post("", status_code=201)
async def create_schedule(
    body: CreateScheduleRequest,
    user: AuthUser = Depends(get_current_user),
    svc: AutomationService = Depends(_svc),
):
    try:
        return _json(
            await svc.create(
                user.user_id,
                user.user_type,
                body.name,
                prompt=body.prompt,
                role=body.role,
                interval_seconds=body.interval_seconds,
                kind=body.kind,
                title=body.title,
                body_markdown=body.body_markdown,
                excerpt=body.excerpt,
            )
        )
    except JobError as exc:
        raise _err(exc) from exc


@router.get("")
async def list_schedules(
    user: AuthUser = Depends(get_current_user), svc: AutomationService = Depends(_svc)
):
    return {"schedules": [_json(s) for s in await svc.list_schedules(user.user_id)]}


@router.patch("/{schedule_id}")
async def update_schedule(
    schedule_id: uuid.UUID,
    body: UpdateScheduleRequest,
    user: AuthUser = Depends(get_current_user),
    svc: AutomationService = Depends(_svc),
):
    try:
        return _json(
            await svc.update(user.user_id, schedule_id, **body.model_dump(exclude_unset=True))
        )
    except JobError as exc:
        raise _err(exc) from exc


@router.delete("/{schedule_id}", status_code=204)
async def delete_schedule(
    schedule_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: AutomationService = Depends(_svc),
):
    try:
        await svc.delete(user.user_id, schedule_id)
    except JobError as exc:
        raise _err(exc) from exc
