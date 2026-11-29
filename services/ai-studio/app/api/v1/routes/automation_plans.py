"""Automation plan routes (S39) — RRULE-driven recurring generation."""

from __future__ import annotations

import uuid
from datetime import datetime
from typing import Any

from fastapi import APIRouter, Depends, HTTPException, Query
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.api.v1.dependencies.features import require_automation_plans
from app.application.job_service import JobError
from app.application.plan_service import PlanService
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/automation-plans", tags=["automation-plans"], dependencies=[Depends(require_automation_plans)])


def _svc(session: AsyncSession = Depends(get_session)) -> PlanService:
    return PlanService(session)


class CreatePlanRequest(BaseModel):
    name: str = Field(min_length=1, max_length=200)
    rrule: str = Field(min_length=1, max_length=500)
    dtstart: datetime | None = None
    config: dict[str, Any] = Field(default_factory=dict)
    publish_policy: str = Field(default="review", pattern="^(review|schedule)$")
    max_runs_per_day: int = Field(default=10, ge=1, le=100)


class UpdatePlanRequest(BaseModel):
    name: str | None = Field(default=None, max_length=200)
    rrule: str | None = None
    dtstart: datetime | None = None
    config: dict[str, Any] | None = None
    publish_policy: str | None = Field(default=None, pattern="^(review|schedule)$")
    max_runs_per_day: int | None = Field(default=None, ge=1, le=100)
    status: str | None = Field(default=None, pattern="^(active|paused|cancelled)$")


def _plan_json(v) -> dict:
    return {
        "id": str(v.id),
        "name": v.name,
        "status": v.status,
        "rrule": v.rrule,
        "dtstart": v.dtstart.isoformat(),
        "config": v.config,
        "publishPolicy": v.publish_policy,
        "nextRunAt": v.next_run_at.isoformat(),
        "lastRunAt": v.last_run_at.isoformat() if v.last_run_at else None,
        "maxRunsPerDay": v.max_runs_per_day,
        "consecutiveFailures": v.consecutive_failures,
        "createdAt": v.created_at.isoformat(),
    }


def _err(exc: JobError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


@router.post("", status_code=201)
async def create_plan(
    body: CreatePlanRequest,
    user: AuthUser = Depends(get_current_user),
    svc: PlanService = Depends(_svc),
):
    try:
        v = await svc.create(
            user.user_id, user.user_type, body.name, body.rrule,
            dtstart=body.dtstart, config=body.config,
            publish_policy=body.publish_policy,
            max_runs_per_day=body.max_runs_per_day,
        )
    except JobError as exc:
        raise _err(exc) from exc
    return _plan_json(v)


@router.get("")
async def list_plans(
    user: AuthUser = Depends(get_current_user),
    svc: PlanService = Depends(_svc),
):
    plans = await svc.list_plans(user.user_id)
    return {"plans": [_plan_json(p) for p in plans]}


@router.get("/{plan_id}")
async def get_plan(
    plan_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: PlanService = Depends(_svc),
):
    try:
        return _plan_json(await svc.get(user.user_id, plan_id))
    except JobError as exc:
        raise _err(exc) from exc


@router.patch("/{plan_id}")
async def update_plan(
    plan_id: uuid.UUID,
    body: UpdatePlanRequest,
    user: AuthUser = Depends(get_current_user),
    svc: PlanService = Depends(_svc),
):
    fields = {k: v for k, v in body.model_dump().items() if v is not None}
    try:
        return _plan_json(await svc.update(user.user_id, plan_id, **fields))
    except JobError as exc:
        raise _err(exc) from exc


@router.delete("/{plan_id}", status_code=204)
async def delete_plan(
    plan_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: PlanService = Depends(_svc),
):
    try:
        await svc.delete(user.user_id, plan_id)
    except JobError as exc:
        raise _err(exc) from exc


@router.get("/{plan_id}/runs")
async def list_runs(
    plan_id: uuid.UUID,
    limit: int = Query(default=50, le=200),
    user: AuthUser = Depends(get_current_user),
    svc: PlanService = Depends(_svc),
):
    try:
        runs = await svc.list_runs(user.user_id, plan_id, limit)
    except JobError as exc:
        raise _err(exc) from exc
    return {
        "runs": [
            {
                "id": str(r["id"]),
                "planId": str(r["plan_id"]),
                "status": r["status"],
                "jobId": str(r["job_id"]) if r["job_id"] else None,
                "postId": str(r["post_id"]) if r["post_id"] else None,
                "scheduledAt": r["scheduled_at"].isoformat() if r["scheduled_at"] else None,
                "attempt": r["attempt"],
                "error": r["error"],
                "createdAt": r["created_at"].isoformat(),
                "finishedAt": r["finished_at"].isoformat() if r["finished_at"] else None,
            }
            for r in runs
        ]
    }
