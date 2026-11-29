"""AI image endpoints — library, generate, import, attach (S37)."""

from __future__ import annotations

import uuid

from fastapi import APIRouter, Depends, File, Form, HTTPException, Query, UploadFile
from fastapi.responses import Response
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.api.v1.dependencies.features import require_images
from app.application.image_service import MAX_IMAGE_BYTES, ImageService, ImageServiceError
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/images", tags=["images"], dependencies=[Depends(require_images)])


def _svc(session: AsyncSession = Depends(get_session)) -> ImageService:
    return ImageService(session)


def _err(exc: ImageServiceError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


class GenerateRequest(BaseModel):
    prompt: str = Field(min_length=1, max_length=2000)
    job_id: uuid.UUID | None = None
    size: str = Field(default="1024x1024", pattern="^(1024x1024|1024x1536|1536x1024)$")


class AttachRequest(BaseModel):
    post_id: uuid.UUID | None = None
    alt_text: str | None = Field(default=None, max_length=500)


@router.get("/library")
async def library(
    q: str | None = Query(default=None, max_length=200),
    limit: int = Query(default=50, ge=1, le=100),
    user: AuthUser = Depends(get_current_user),
    svc: ImageService = Depends(_svc),
):
    """Search the user's existing Blog media library (image_mode=library)."""
    try:
        items = await svc.library(user.user_id, q=q, limit=limit)
    except Exception as exc:
        raise HTTPException(status_code=502, detail={"code": "BLOG_UNAVAILABLE", "message": str(exc)}) from exc
    return {"items": items}


@router.post("/generate", status_code=201)
async def generate(
    body: GenerateRequest,
    user: AuthUser = Depends(get_current_user),
    svc: ImageService = Depends(_svc),
):
    try:
        return await svc.generate(user.user_id, body.prompt, body.job_id, body.size)
    except ImageServiceError as exc:
        raise _err(exc) from exc


@router.post("/import", status_code=201)
async def import_image(
    file: UploadFile = File(...),
    job_id: uuid.UUID | None = Form(default=None),
    user: AuthUser = Depends(get_current_user),
    svc: ImageService = Depends(_svc),
):
    """Stage a user-uploaded image for later attach (magic-byte validated)."""
    data = await file.read(MAX_IMAGE_BYTES + 1)
    try:
        return await svc.import_upload(
            user.user_id, file.filename or "upload", file.content_type or "", data, job_id
        )
    except ImageServiceError as exc:
        raise _err(exc) from exc


@router.get("")
async def list_images(
    limit: int = Query(default=50, ge=1, le=100),
    user: AuthUser = Depends(get_current_user),
    svc: ImageService = Depends(_svc),
):
    return {"images": await svc.list_mine(user.user_id, limit)}


@router.get("/{image_id}/file")
async def image_file(
    image_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: ImageService = Depends(_svc),
):
    """Preview/download staged image bytes."""
    try:
        data, mime = await svc.file_bytes(image_id, user.user_id)
    except ImageServiceError as exc:
        raise _err(exc) from exc
    return Response(content=data, media_type=mime)


@router.post("/{image_id}/attach")
async def attach(
    image_id: uuid.UUID,
    body: AttachRequest,
    user: AuthUser = Depends(get_current_user),
    svc: ImageService = Depends(_svc),
):
    """Push staged image to Blog media library; optionally attach to a post."""
    try:
        return await svc.attach(image_id, user.user_id, body.post_id, body.alt_text)
    except ImageServiceError as exc:
        raise _err(exc) from exc
