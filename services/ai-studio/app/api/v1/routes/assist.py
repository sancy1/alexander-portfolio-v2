"""Editor assistant endpoint (S34) — POST /api/v1/ai/assist.

Returns a proposal/diff — never silently overwrites content. The client
applies accepted changes.
"""

from __future__ import annotations

from fastapi import APIRouter, Depends, HTTPException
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
