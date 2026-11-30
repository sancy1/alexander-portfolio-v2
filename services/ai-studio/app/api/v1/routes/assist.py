"""Editor assistant endpoint (S34) — POST /api/v1/ai/assist.

Returns a proposal/diff — never silently overwrites content. The client
applies accepted changes.
"""

from __future__ import annotations

from fastapi import APIRouter, Depends, HTTPException, Request
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.api.v1.dependencies.features import require_assist
from app.application.assistant_service import AssistantError, AssistantService, list_actions
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai", tags=["assistant"], dependencies=[Depends(require_assist)])


class AssistRequest(BaseModel):
    action: str = Field(min_length=1, max_length=50)
    content: str = Field(min_length=1, max_length=100_000)
    selection: str | None = Field(default=None, max_length=100_000)
    audience: str | None = Field(default=None, max_length=500)


@router.get("/assist/actions")
async def get_actions(user: AuthUser = Depends(get_current_user)):
    """List available assistant actions."""
    return {"actions": list_actions()}


@router.post("/assist")
async def assist(
    body: AssistRequest,
    user: AuthUser = Depends(get_current_user),
    session: AsyncSession = Depends(get_session),
):
    """Run an editor-assist action; returns proposal + optional unified diff."""
    svc = AssistantService(session)
    try:
        return await svc.assist(
            user.user_id,
            user.user_type,
            body.action,
            body.content,
            selection=body.selection,
            audience=body.audience,
        )
    except AssistantError as exc:
        raise HTTPException(
            status_code=exc.status, detail={"code": exc.code, "message": str(exc)}
        ) from exc


class BlogBriefRequest(BaseModel):
    idea: str = Field(min_length=1, max_length=5000)
    audience: str | None = Field(default=None, max_length=500)
    tone: str | None = Field(default=None, max_length=200)
    create_job: bool = False
    with_image: bool = True


@router.post("/assist/blog-brief")
async def blog_brief(
    body: BlogBriefRequest,
    request: Request,
    user: AuthUser = Depends(get_current_user),
    session: AsyncSession = Depends(get_session),
):
    """Conversational blog planning: free-text idea → structured brief.

    With create_job=true the brief is compiled into a generation prompt and
    enqueued immediately (image_mode='generate' when with_image=true), so a
    user can go from one sentence to a drafted blog + cover image.
    """
    from app.application.job_service import JobError, JobService
    from app.application.usage_service import UsageLimitExceeded

    svc = AssistantService(session)
    try:
        result = await svc.blog_brief(
            user.user_id,
            user.user_type,
            body.idea,
            audience=body.audience,
            tone=body.tone,
            correlation_id=getattr(request.state, "correlation_id", None),
        )
    except AssistantError as exc:
        raise HTTPException(
            status_code=exc.status, detail={"code": exc.code, "message": str(exc)}
        ) from exc

    if not body.create_job:
        return result

    brief = result["brief"]
    job_svc = JobService(session)
    try:
        job = await job_svc.enqueue(
            user.user_id,
            AssistantService.brief_to_job_prompt(brief),
            role="primary",
            max_tokens=8192,
            temperature=0.7,
            correlation_id=getattr(request.state, "correlation_id", None),
            user_type=user.user_type,
            title=brief.get("title"),
            image_mode="generate" if body.with_image and brief.get("imagePrompt") else None,
            image_prompt=brief.get("imagePrompt") or None,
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

    return {
        **result,
        "job": {
            "id": str(job.id),
            "status": job.status,
            "title": job.title,
            "imageMode": "generate" if body.with_image else None,
        },
    }
