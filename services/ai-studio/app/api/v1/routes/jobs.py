"""Generation job endpoints (S15) — enqueue, poll, cancel."""

from __future__ import annotations

import uuid

from fastapi import APIRouter, Depends, HTTPException, Query, Request
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.application.job_service import JobError, JobService, JobView
from app.application.usage_service import UsageLimitExceeded
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/jobs", tags=["jobs"])


def _svc(session: AsyncSession = Depends(get_session)) -> JobService:
    return JobService(session)


class CreateJobRequest(BaseModel):
    prompt: str = Field(min_length=1, max_length=50_000)
    role: str = Field(default="primary", pattern="^(primary|secondary|fallback)$")
    max_tokens: int | None = Field(default=None, ge=1, le=32_768)
    temperature: float = Field(default=0.7, ge=0.0, le=2.0)


def _job_json(v: JobView) -> dict:
    return {
        "id": str(v.id),
        "status": v.status,
        "prompt": v.prompt,
        "role": v.role,
        "resultText": v.result_text,
        "errorCode": v.error_code,
        "errorMessage": v.error_message,
        "provider": v.provider,
        "model": v.model,
        "promptTokens": v.prompt_tokens,
        "completionTokens": v.completion_tokens,
        "createdAt": v.created_at.isoformat() if v.created_at else None,
        "finishedAt": v.finished_at.isoformat() if v.finished_at else None,
    }


@router.post("", status_code=202)
async def create_job(
    body: CreateJobRequest,
    request: Request,
    user: AuthUser = Depends(get_current_user),
    svc: JobService = Depends(_svc),
):
    """Enqueue a generation job. Reserves a daily job slot atomically."""
    try:
        v = await svc.enqueue(
            user.user_id,
            body.prompt,
            body.role,
            body.max_tokens,
            body.temperature,
            correlation_id=getattr(request.state, "correlation_id", None),
            user_type=user.user_type,
        )
    except UsageLimitExceeded as exc:
        raise HTTPException(
            status_code=429,
            detail={"code": exc.code, "message": str(exc)},
            headers={"Retry-After": str(exc.retry_after_seconds or 3600)},
        ) from exc
    except JobError as exc:
        raise HTTPException(
            status_code=exc.status, detail={"code": exc.code, "message": str(exc)}
        ) from exc
    return _job_json(v)


@router.get("")
async def list_jobs(
    limit: int = Query(default=20, le=100),
    status: str | None = None,
    user: AuthUser = Depends(get_current_user),
    svc: JobService = Depends(_svc),
):
    jobs = await svc.list_jobs(user.user_id, limit, status)
    return {"jobs": [_job_json(j) for j in jobs]}


@router.get("/{job_id}")
async def get_job(
    job_id: uuid.UUID, user: AuthUser = Depends(get_current_user), svc: JobService = Depends(_svc)
):
    try:
        return _job_json(await svc.get(user.user_id, job_id))
    except JobError as exc:
        raise HTTPException(
            status_code=exc.status, detail={"code": exc.code, "message": str(exc)}
        ) from exc


@router.post("/{job_id}/cancel")
async def cancel_job(
    job_id: uuid.UUID, user: AuthUser = Depends(get_current_user), svc: JobService = Depends(_svc)
):
    try:
        return _job_json(await svc.cancel(user.user_id, job_id))
    except JobError as exc:
        raise HTTPException(
            status_code=exc.status, detail={"code": exc.code, "message": str(exc)}
        ) from exc


@router.post("/{job_id}/retry")
async def retry_job(
    job_id: uuid.UUID, user: AuthUser = Depends(get_current_user), svc: JobService = Depends(_svc)
):
    try:
        return _job_json(await svc.retry(user.user_id, job_id))
    except JobError as exc:
        raise HTTPException(
            status_code=exc.status, detail={"code": exc.code, "message": str(exc)}
        ) from exc


_TERMINAL = {"succeeded", "failed", "cancelled"}


@router.get("/{job_id}/stream")
async def stream_job(
    job_id: uuid.UUID,
    after_seq: int = Query(default=0, ge=0),
    user: AuthUser = Depends(get_current_user),
    svc: JobService = Depends(_svc),
):
    """SSE replay of persisted job events; reconnect with after_seq to resume."""
    import asyncio
    import json as _json

    from fastapi.responses import StreamingResponse

    try:
        await svc.get(user.user_id, job_id)  # ownership check
    except JobError as exc:
        raise HTTPException(
            status_code=exc.status, detail={"code": exc.code, "message": str(exc)}
        ) from exc

    async def event_stream():
        seq = after_seq
        idle = 0
        while True:
            events = await svc.get_events(job_id, after_seq=seq)
            for ev in events:
                seq = ev["seq"]
                yield f"id: {seq}\nevent: {ev['type']}\ndata: {_json.dumps(ev['data'])}\n\n"
                if ev["type"] in _TERMINAL:
                    yield "event: done\ndata: {}\n\n"
                    return
            job = await svc.get(user.user_id, job_id)
            if job.status in _TERMINAL:
                yield f"event: done\ndata: {_json.dumps({'status': job.status})}\n\n"
                return
            idle += 1
            if idle > 300:  # ~5 min max stream lifetime
                yield "event: timeout\ndata: {}\n\n"
                return
            await asyncio.sleep(1.0)

    return StreamingResponse(
        event_stream(),
        media_type="text/event-stream",
        headers={"Cache-Control": "no-cache", "X-Accel-Buffering": "no"},
    )
