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
        return await _openai_images_call(
            "https://api.openai.com/v1", self.model, self._api_key, prompt, size
        )


class OpenAICompatImageProvider(ImageProvider):
    """Image generation against any OpenAI-compatible /images/generations endpoint.

    Used for user-supplied providers (BYOK custom endpoints) and platform
    image-role models — lets users point image generation at a different
    provider/model than text generation.
    """

    name = "custom"

    def __init__(self, base_url: str, api_key: str | None, model: str) -> None:
        self._base_url = base_url.rstrip("/")
        self._api_key = api_key
        self.model = model
        self.name = f"custom:{model}"

    async def generate(self, prompt: str, size: str = "1024x1024") -> GeneratedImage:
        return await _openai_images_call(self._base_url, self.model, self._api_key, prompt, size)


async def _openai_images_call(
    base_url: str, model: str, api_key: str | None, prompt: str, size: str
) -> GeneratedImage:
    headers = {"Authorization": f"Bearer {api_key}"} if api_key else {}
    async with httpx.AsyncClient(timeout=120) as client:
        resp = await client.post(
            f"{base_url}/images/generations",
            headers=headers,
            json={"model": model, "prompt": prompt, "size": size, "n": 1},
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

    # ---- provider resolution ----
    #
    # Image generation is routed independently from text generation so a user
    # can point images at a different provider/model (e.g. a high-res image
    # model) than their text LLM. Resolution order:
    #   1. user custom model with role='image'  (BYOK custom endpoint)
    #   2. user BYOK platform key for 'openai'  (platform provider, user key)
    #   3. platform ai_models row with role='image'
    #   4. env fallback (IMAGE_PROVIDER / OPENAI_API_KEY)

    def _env_provider(self) -> ImageProvider:
        kind = os.environ.get("IMAGE_PROVIDER", "fake").lower()
        if kind == "openai":
            key = os.environ.get("OPENAI_API_KEY", "")
            if key:
                return OpenAIImageProvider(key)
        return FakeImageProvider()

    async def _resolve_provider(self, user_id: uuid.UUID) -> ImageProvider:
        try:
            custom = await self._custom_image_provider(user_id)
            if custom is not None:
                return custom
        except Exception as exc:  # noqa: BLE001 — fall through to next source
            logger.warning("custom image provider lookup failed", error=str(exc))
        try:
            byok = await self._byok_image_provider(user_id)
            if byok is not None:
                return byok
        except Exception as exc:  # noqa: BLE001
            logger.warning("byok image provider lookup failed", error=str(exc))
        try:
            platform = await self._platform_image_provider()
            if platform is not None:
                return platform
        except Exception as exc:  # noqa: BLE001
            logger.warning("platform image provider lookup failed", error=str(exc))
        return self._env_provider()

    async def _custom_image_provider(self, user_id: uuid.UUID) -> ImageProvider | None:
        """User-registered model with role='image' on a custom provider."""
        from sqlalchemy import select as sa_select

        from app.application.custom_provider_service import CustomProviderService
        from app.domain.models import UserAIModel, UserAIProvider

        result = await self._session.execute(
            sa_select(UserAIModel, UserAIProvider)
            .join(UserAIProvider, UserAIProvider.id == UserAIModel.user_provider_id)
            .where(
                UserAIModel.user_id == user_id,
                UserAIModel.role == "image",
                UserAIModel.enabled.is_(True),
                UserAIProvider.status == "active",
            )
            .order_by(UserAIModel.priority)
            .limit(1)
        )
        pair = result.first()
        if not pair:
            return None
        model, provider = pair
        if provider.adapter == "fake":
            return FakeImageProvider()
        api_key = await CustomProviderService(self._session).get_key_for_generation(
            user_id, provider.name
        )
        return OpenAICompatImageProvider(provider.base_url, api_key, model.model_name)

    async def _byok_image_provider(self, user_id: uuid.UUID) -> ImageProvider | None:
        """User's own OpenAI platform key (BYOK) for image generation."""
        from app.application.byok_service import ByokService

        key = await ByokService(self._session).get_decrypted_for_user(user_id, "openai")
        if not key:
            return None
        return OpenAIImageProvider(key)

    async def _platform_image_provider(self) -> ImageProvider | None:
        """Admin-catalogued platform model with role='image'."""
        from sqlalchemy import select as sa_select

        from app.domain.models import AIModel, AIProvider

        result = await self._session.execute(
            sa_select(AIModel, AIProvider)
            .join(AIProvider, AIProvider.id == AIModel.provider_id)
            .where(
                AIModel.role == "image",
                AIModel.enabled.is_(True),
                AIProvider.enabled.is_(True),
                AIModel.visibility == "platform",
            )
            .order_by(AIModel.priority)
            .limit(1)
        )
        pair = result.first()
        if not pair:
            return None
        model, provider = pair
        if provider.adapter == "fake":
            return FakeImageProvider()
        if provider.adapter != "openai-compatible":
            return None  # anthropic etc. have no images API
        env_keys = {
            "openai": os.environ.get("OPENAI_API_KEY", ""),
            "groq": os.environ.get("GROQ_API_KEY", ""),
        }
        api_key = env_keys.get(provider.name, "")
        if not api_key:
            return None
        return OpenAICompatImageProvider(
            provider.base_url or "https://api.openai.com/v1", api_key, model.model_name
        )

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

        provider = await self._resolve_provider(user_id)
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
