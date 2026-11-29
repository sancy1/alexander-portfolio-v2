"""AI image generation, library matching and import staging (S37).

Flow: generate/import → generated_images row (bytes staged) → user selects →
attach() pushes bytes to Blog /internal/v1/media/import → media_id linked to
draft via post_id. Library mode searches the user's existing Blog media.
"""

from __future__ import annotations

import base64
import os
import uuid
from dataclasses import dataclass

import httpx
import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

logger = structlog.get_logger("image_service")

MAX_IMAGE_BYTES = 5 * 1024 * 1024  # 5 MB
ALLOWED_MIMES = {"image/png", "image/jpeg", "image/webp"}

# 1x1 transparent PNG — deterministic fake-provider output.
_FAKE_PNG = base64.b64decode(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="
)


@dataclass
class GeneratedImage:
    bytes_: bytes
    mime: str
    width: int | None
    height: int | None
    cost_usd: float


class ImageProvider:
    """Provider adapter for image generation."""

    name = "base"
    model = "base"

    async def generate(self, prompt: str, size: str = "1024x1024") -> GeneratedImage:
        raise NotImplementedError


class FakeImageProvider(ImageProvider):
    name = "fake"
    model = "fake-image-1"

    async def generate(self, prompt: str, size: str = "1024x1024") -> GeneratedImage:
        # Deterministic-ish: vary a mid-file byte by prompt hash (signature intact).
        seed = sum(prompt.encode()) % 251
        data = _FAKE_PNG[:40] + bytes([seed]) + _FAKE_PNG[41:]
        return GeneratedImage(data, "image/png", 1024, 1024, 0.0)


class OpenAIImageProvider(ImageProvider):
    name = "openai"

    def __init__(self, api_key: str, model: str | None = None) -> None:
        self._api_key = api_key
        self.model = model or os.environ.get("OPENAI_IMAGE_MODEL", "gpt-image-1")

    async def generate(self, prompt: str, size: str = "1024x1024") -> GeneratedImage:
        async with httpx.AsyncClient(timeout=120) as client:
            resp = await client.post(
                "https://api.openai.com/v1/images/generations",
                headers={"Authorization": f"Bearer {self._api_key}"},
                json={
                    "model": self.model,
                    "prompt": prompt,
                    "size": size,
                    "n": 1,
                },
            )
            resp.raise_for_status()
            payload = resp.json()
        item = payload["data"][0]
        if item.get("b64_json"):
            data = base64.b64decode(item["b64_json"])
        elif item.get("url"):
            async with httpx.AsyncClient(timeout=60) as client:
                img = await client.get(item["url"])
                img.raise_for_status()
                data = img.content
        else:
            raise RuntimeError("image provider returned no data")
        # gpt-image-1 pricing ~ $0.04-0.19/image depending on quality/size.
        cost = 0.04 if size == "1024x1024" else 0.08
        return GeneratedImage(data, "image/png", None, None, cost)


def _sniff_mime(data: bytes) -> str | None:
    if data[:8] == b"\x89PNG\r\n\x1a\n":
        return "image/png"
    if data[:3] == b"\xff\xd8\xff":
        return "image/jpeg"
    if data[:4] == b"RIFF" and data[8:12] == b"WEBP":
        return "image/webp"
    return None


class ImageServiceError(Exception):
    def __init__(self, code: str, message: str, status: int = 400):
        super().__init__(message)
        self.code = code
        self.status = status


class ImageService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    # ---- provider ----

    def _provider(self) -> ImageProvider:
        kind = os.environ.get("IMAGE_PROVIDER", "fake").lower()
        if kind == "openai":
            key = os.environ.get("OPENAI_API_KEY", "")
            if key:
                return OpenAIImageProvider(key)
        return FakeImageProvider()

    async def _check_budget(self, user_id: uuid.UUID) -> None:
        limit = int(os.environ.get("FREE_DAILY_IMAGES", "20"))
        row = (
            await self._session.execute(
                text(
                    """
                    SELECT count(*) FROM ai_studio.generated_images
                    WHERE user_id = :u AND created_at >= date_trunc('day', now())
                    """
                ),
                {"u": user_id},
            )
        ).scalar()
        if (row or 0) >= limit:
            raise ImageServiceError("IMAGE_LIMIT", "daily image generation limit reached", 429)

    # ---- library ----

    async def library(
        self, user_id: uuid.UUID, q: str | None = None, limit: int = 50
    ) -> list[dict]:
        from app.infrastructure.blog_client import get_blog_client

        return await get_blog_client().list_media(str(user_id), q=q, limit=limit)

    # ---- generate ----

    async def generate(
        self,
        user_id: uuid.UUID,
        prompt: str,
        job_id: uuid.UUID | None = None,
        size: str = "1024x1024",
    ) -> dict:
        prompt = (prompt or "").strip()
        if not prompt:
            raise ImageServiceError("EMPTY_PROMPT", "prompt is required")
        if len(prompt) > 2000:
            raise ImageServiceError("PROMPT_TOO_LONG", "prompt exceeds 2000 chars", 400)
        await self._check_budget(user_id)

        provider = self._provider()
        image_id = uuid.uuid4()
        try:
            result = await provider.generate(prompt, size)
        except Exception as exc:
            logger.warning("image generation failed", error=str(exc))
            await self._session.execute(
                text(
                    """
                    INSERT INTO ai_studio.generated_images
                        (id, user_id, job_id, prompt, provider, model, status, error, created_at, updated_at)
                    VALUES (:id, :u, :job, :p, :prov, :m, 'failed', :err, now(), now())
                    """
                ),
                {
                    "id": image_id,
                    "u": user_id,
                    "job": job_id,
                    "p": prompt,
                    "prov": provider.name,
                    "m": provider.model,
                    "err": str(exc)[:500],
                },
            )
            await self._session.commit()
            raise ImageServiceError("GENERATION_FAILED", "image provider failed", 502) from exc

        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.generated_images
                    (id, user_id, job_id, prompt, provider, model, status, mime,
                     image_data, width, height, cost_usd, created_at, updated_at)
                VALUES (:id, :u, :job, :p, :prov, :m, 'ready', :mime,
                        :data, :w, :h, :cost, now(), now())
                """
            ),
            {
                "id": image_id,
                "u": user_id,
                "job": job_id,
                "p": prompt,
                "prov": provider.name,
                "m": provider.model,
                "mime": result.mime,
                "data": result.bytes_,
                "w": result.width,
                "h": result.height,
                "cost": result.cost_usd,
            },
        )
        # Metering: image row in usage ledger (0 tokens, real cost).
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.usage_ledger
                    (user_id, job_id, provider, model, prompt_tokens,
                     completion_tokens, total_tokens, cost_usd, source)
                VALUES (:u, :job, :prov, :model, 0, 0, 0, :cost, 'platform')
                """
            ),
            {
                "u": user_id,
                "job": job_id,
                "prov": f"image:{provider.name}",
                "model": provider.model,
                "cost": result.cost_usd,
            },
        )
        await self._session.commit()
        return {
            "imageId": str(image_id),
            "status": "ready",
            "mime": result.mime,
            "provider": provider.name,
            "model": provider.model,
            "costUsd": result.cost_usd,
        }

    # ---- import (user upload staged for attach) ----

    async def import_upload(
        self,
        user_id: uuid.UUID,
        filename: str,
        content_type: str,
        data: bytes,
        job_id: uuid.UUID | None = None,
    ) -> dict:
        if not data:
            raise ImageServiceError("EMPTY_FILE", "file is required")
        if len(data) > MAX_IMAGE_BYTES:
            raise ImageServiceError("FILE_TOO_LARGE", "image exceeds 5 MB", 413)
        mime = _sniff_mime(data)
        if mime is None or mime not in ALLOWED_MIMES:
            raise ImageServiceError("UNSUPPORTED_TYPE", "only png/jpeg/webp allowed", 415)
        if content_type and content_type not in ALLOWED_MIMES:
            raise ImageServiceError("UNSUPPORTED_TYPE", "declared type not allowed", 415)

        image_id = uuid.uuid4()
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.generated_images
                    (id, user_id, job_id, prompt, provider, model, status, mime,
                     image_data, created_at, updated_at)
                VALUES (:id, :u, :job, :p, 'import', 'user-upload', 'ready', :mime,
                        :data, now(), now())
                """
            ),
            {
                "id": image_id,
                "u": user_id,
                "job": job_id,
                "p": filename or "imported image",
                "mime": mime,
                "data": data,
            },
        )
        await self._session.commit()
        return {"imageId": str(image_id), "status": "ready", "mime": mime}

    # ---- attach to Blog ----

    async def _get_owned(self, image_id: uuid.UUID, user_id: uuid.UUID) -> dict:
        row = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT id, status, mime, image_data, prompt, attached_media_id
                    FROM ai_studio.generated_images
                    WHERE id = :id AND user_id = :u
                    """
                    ),
                    {"id": image_id, "u": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            raise ImageServiceError("NOT_FOUND", "image not found", 404)
        return dict(row)

    async def attach(
        self,
        image_id: uuid.UUID,
        user_id: uuid.UUID,
        post_id: uuid.UUID | None = None,
        alt_text: str | None = None,
    ) -> dict:
        row = await self._get_owned(image_id, user_id)
        if row["status"] == "attached":
            return {
                "imageId": str(image_id),
                "status": "attached",
                "mediaId": str(row["attached_media_id"]),
                "duplicate": True,
            }
        if row["status"] != "ready" or not row["image_data"]:
            raise ImageServiceError("NOT_READY", f"image status is '{row['status']}'", 409)

        from app.infrastructure.blog_client import get_blog_client

        ext = {"image/png": "png", "image/jpeg": "jpg", "image/webp": "webp"}.get(
            row["mime"], "png"
        )
        filename = f"ai-{image_id}.{ext}"
        try:
            resp = await get_blog_client().import_media(
                str(user_id),
                bytes(row["image_data"]),
                filename,
                row["mime"],
                alt_text=alt_text or (row["prompt"] or "")[:200] or None,
                post_id=str(post_id) if post_id else None,
            )
        except Exception as exc:
            logger.warning("blog media import failed", image_id=str(image_id), error=str(exc))
            raise ImageServiceError(
                "BLOG_IMPORT_FAILED", "failed to store image in blog", 502
            ) from exc

        media_id = resp.get("media_id")
        await self._session.execute(
            text(
                """
                UPDATE ai_studio.generated_images
                SET status = 'attached', attached_media_id = :mid,
                    attached_post_id = :pid, updated_at = now()
                WHERE id = :id
                """
            ),
            {"mid": media_id, "pid": post_id, "id": image_id},
        )
        await self._session.commit()
        return {
            "imageId": str(image_id),
            "status": "attached",
            "mediaId": media_id,
            "url": resp.get("url"),
            "thumbnailUrl": resp.get("thumbnail_url"),
        }

    # ---- reads ----

    async def list_mine(self, user_id: uuid.UUID, limit: int = 50) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                    SELECT id, prompt, provider, model, status, mime, cost_usd,
                           attached_media_id, attached_post_id, created_at
                    FROM ai_studio.generated_images
                    WHERE user_id = :u
                    ORDER BY created_at DESC
                    LIMIT :lim
                    """
                    ),
                    {"u": user_id, "lim": min(limit, 100)},
                )
            )
            .mappings()
            .all()
        )
        return [
            {
                "imageId": str(r["id"]),
                "prompt": r["prompt"],
                "provider": r["provider"],
                "model": r["model"],
                "status": r["status"],
                "mime": r["mime"],
                "costUsd": float(r["cost_usd"] or 0),
                "mediaId": str(r["attached_media_id"]) if r["attached_media_id"] else None,
                "postId": str(r["attached_post_id"]) if r["attached_post_id"] else None,
                "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
            }
            for r in rows
        ]

    async def file_bytes(self, image_id: uuid.UUID, user_id: uuid.UUID) -> tuple[bytes, str]:
        row = await self._get_owned(image_id, user_id)
        if row["status"] == "failed" or not row["image_data"]:
            raise ImageServiceError("NO_IMAGE", "image has no data", 404)
        return bytes(row["image_data"]), row["mime"]
