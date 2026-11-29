"""Prompt library endpoints (S34) — community prompts, versions, ratings,
favourites, moderation.
"""

from __future__ import annotations

import uuid

from fastapi import APIRouter, Depends, HTTPException, Query
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.api.v1.routes.admin import _require_admin
from app.application.prompt_library_service import PromptLibraryError, PromptLibraryService
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/prompts", tags=["prompts"])


def _svc(session: AsyncSession = Depends(get_session)) -> PromptLibraryService:
    return PromptLibraryService(session)


def _err(exc: PromptLibraryError) -> HTTPException:
    return HTTPException(status_code=exc.status, detail={"code": exc.code, "message": str(exc)})


class CreatePromptRequest(BaseModel):
    name: str = Field(min_length=1, max_length=100)
    description: str | None = Field(default=None, max_length=2000)
    template: str = Field(min_length=1, max_length=50_000)
    variables: list[str] = Field(default_factory=list, max_length=50)
    category: str | None = Field(default=None, max_length=50)
    tags: list[str] = Field(default_factory=list, max_length=20)
    examples: list[str] = Field(default_factory=list, max_length=10)
    submit_community: bool = False


class VersionRequest(BaseModel):
    template: str = Field(min_length=1, max_length=50_000)
    variables: list[str] = Field(default_factory=list, max_length=50)


class MetaRequest(BaseModel):
    description: str | None = Field(default=None, max_length=2000)
    category: str | None = Field(default=None, max_length=50)
    tags: list[str] | None = None
    examples: list[str] | None = None


class RateRequest(BaseModel):
    rating: int = Field(ge=1, le=5)


class ModerateRequest(BaseModel):
    approve: bool


@router.get("")
async def list_prompts(
    visibility: str | None = Query(default=None, pattern="^(platform|shared|private)$"),
    category: str | None = None,
    tag: str | None = None,
    favourites: bool = False,
    q: str | None = Query(default=None, max_length=200),
    sort: str = Query(default="rating", pattern="^(rating|uses|newest|name)$"),
    limit: int = Query(default=50, ge=1, le=100),
    offset: int = Query(default=0, ge=0),
    user: AuthUser = Depends(get_current_user),
    svc: PromptLibraryService = Depends(_svc),
):
    return {
        "prompts": await svc.list_prompts(
            user.user_id,
            visibility=visibility,
            category=category,
            tag=tag,
            favourites_only=favourites,
            search=q,
            sort=sort,
            limit=limit,
            offset=offset,
        )
    }


@router.post("", status_code=201)
async def create_prompt(
    body: CreatePromptRequest,
    user: AuthUser = Depends(get_current_user),
    svc: PromptLibraryService = Depends(_svc),
):
    try:
        return await svc.create_prompt(
            user.user_id,
            name=body.name,
            description=body.description,
            template=body.template,
            variables=body.variables,
            category=body.category,
            tags=body.tags,
            examples=body.examples,
            submit_community=body.submit_community,
        )
    except PromptLibraryError as exc:
        raise _err(exc) from exc


@router.get("/pending")
async def list_pending(
    limit: int = Query(default=50, ge=1, le=100),
    offset: int = Query(default=0, ge=0),
    _admin: AuthUser = Depends(_require_admin),
    svc: PromptLibraryService = Depends(_svc),
):
    return {"prompts": await svc.list_pending(limit=limit, offset=offset)}


@router.post("/{prompt_id}/moderate")
async def moderate(
    prompt_id: uuid.UUID,
    body: ModerateRequest,
    _admin: AuthUser = Depends(_require_admin),
    svc: PromptLibraryService = Depends(_svc),
):
    try:
        return await svc.moderate(prompt_id, body.approve)
    except PromptLibraryError as exc:
        raise _err(exc) from exc


@router.get("/{prompt_id}")
async def get_prompt(
    prompt_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: PromptLibraryService = Depends(_svc),
):
    try:
        prompt = await svc.get_prompt(user.user_id, prompt_id)
        prompt["versions"] = await svc.get_versions(prompt_id)
        return prompt
    except PromptLibraryError as exc:
        raise _err(exc) from exc


@router.post("/{prompt_id}/versions", status_code=201)
async def add_version(
    prompt_id: uuid.UUID,
    body: VersionRequest,
    user: AuthUser = Depends(get_current_user),
    svc: PromptLibraryService = Depends(_svc),
):
    try:
        return await svc.add_version(user.user_id, prompt_id, body.template, body.variables)
    except PromptLibraryError as exc:
        raise _err(exc) from exc


@router.patch("/{prompt_id}")
async def update_meta(
    prompt_id: uuid.UUID,
    body: MetaRequest,
    user: AuthUser = Depends(get_current_user),
    svc: PromptLibraryService = Depends(_svc),
):
    try:
        return await svc.update_meta(
            user.user_id,
            prompt_id,
            description=body.description,
            category=body.category,
            tags=body.tags,
            examples=body.examples,
        )
    except PromptLibraryError as exc:
        raise _err(exc) from exc


@router.delete("/{prompt_id}", status_code=204)
async def delete_prompt(
    prompt_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: PromptLibraryService = Depends(_svc),
):
    try:
        await svc.delete_prompt(user.user_id, prompt_id)
    except PromptLibraryError as exc:
        raise _err(exc) from exc


@router.post("/{prompt_id}/favourite")
async def toggle_favourite(
    prompt_id: uuid.UUID,
    user: AuthUser = Depends(get_current_user),
    svc: PromptLibraryService = Depends(_svc),
):
    try:
        fav = await svc.toggle_favourite(user.user_id, prompt_id)
        return {"isFavourite": fav}
    except PromptLibraryError as exc:
        raise _err(exc) from exc


@router.post("/{prompt_id}/rate")
async def rate(
    prompt_id: uuid.UUID,
    body: RateRequest,
    user: AuthUser = Depends(get_current_user),
    svc: PromptLibraryService = Depends(_svc),
):
    try:
        return await svc.rate(user.user_id, prompt_id, body.rating)
    except PromptLibraryError as exc:
        raise _err(exc) from exc
