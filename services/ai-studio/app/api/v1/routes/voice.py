"""Voice-to-post routes (S40) — transcription, edit, draft conversion."""

from __future__ import annotations

import uuid

from fastapi import APIRouter, Depends, File, Form, HTTPException, UploadFile
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.api.v1.dependencies.features import require_voice
from app.application.job_service import JobError
from app.application.voice_service import VoiceService, VoiceServiceError
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/voice", tags=["voice"], dependencies=[Depends(require_voice)])


def _svc(session: AsyncSession = Depends(get_session)) -> VoiceService:
    return VoiceService(session)


class TranscriptUpdate(BaseModel):
    transcript: str = Field(min_length=1, max_length=100_000)


class ToDraftRequest(BaseModel):
    title: str | None = Field(default=None, max_length=300)


def _err(exc: JobError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


@router.post("/transcribe", status_code=201)
async def transcribe(
    file: UploadFile = File(...),
    remove_fillers: bool = Form(default=True),
    user: AuthUser = Depends(get_current_user),
    svc: VoiceService = Depends(_svc),
):
    """Upload audio (≤25MB, ≤10min) → transcript + optional structured HTML."""
    audio = await file.read()
    try:
        return await svc.transcribe(
            user.user_id,
            file.filename or "audio",
            file.content_type or "",
            audio,
            remove_fillers_flag=remove_fillers,
        )
    except VoiceServiceError as exc:
        raise _err(exc) from exc


@router.get("/sessions/{session_id}")
async def get_session(
    session_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: VoiceService = Depends(_svc),
):
    try:
        return await svc.get(user.user_id, session_id)
    except VoiceServiceError as exc:
        raise _err(exc) from exc


@router.patch("/sessions/{session_id}")
async def update_transcript(
    session_id: uuid.UUID,
    body: TranscriptUpdate,
    user: AuthUser = Depends(get_current_user),
    svc: VoiceService = Depends(_svc),
):
    """Edit the transcript before converting to a draft."""
    try:
        return await svc.update_transcript(user.user_id, session_id, body.transcript)
    except VoiceServiceError as exc:
        raise _err(exc) from exc


@router.post("/sessions/{session_id}/to-draft", status_code=202)
async def to_draft(
    session_id: uuid.UUID,
    body: ToDraftRequest | None = None,
    user: AuthUser = Depends(get_current_user),
    svc: VoiceService = Depends(_svc),
):
    """Structure transcript → generation job → Blog draft (S18 handoff)."""
    try:
        return await svc.to_draft(
            user.user_id, user.user_type, session_id,
            title=body.title if body else None,
        )
    except VoiceServiceError as exc:
        raise _err(exc) from exc
    except JobError as exc:
        raise _err(exc) from exc


@router.delete("/sessions/{session_id}", status_code=204)
async def delete_session(
    session_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: VoiceService = Depends(_svc),
):
    try:
        await svc.delete(user.user_id, session_id)
    except VoiceServiceError as exc:
        raise _err(exc) from exc
