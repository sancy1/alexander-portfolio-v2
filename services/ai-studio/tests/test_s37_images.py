"""S37 tests: image service — generate/import/attach/metering."""

from __future__ import annotations

import os
import uuid
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"
os.environ["IMAGE_PROVIDER"] = "fake"

from app.application.image_service import (
    FakeImageProvider,
    ImageService,
    ImageServiceError,
    _sniff_mime,
)


def _session(scalar=None, first=None, rows=None):
    session = AsyncMock()
    result = MagicMock()
    result.scalar.return_value = scalar
    result.mappings.return_value.first.return_value = first
    result.mappings.return_value.all.return_value = rows or []
    result.first.return_value = first
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


PNG = bytes.fromhex(
    "89504e470d0a1a0a0000000d494844520000000100000001080600000"
    "01f15c4890000000d49444154789c626001000000ffff030000060005"
    "57bfabd40000000049454e44ae426082"
)


# ---- provider ----


@pytest.mark.asyncio
async def test_fake_provider_returns_png():
    result = await FakeImageProvider().generate("a cat")
    assert result.mime == "image/png"
    assert result.bytes_.startswith(b"\x89PNG")
    assert result.cost_usd == 0.0


# ---- sniff ----


def test_sniff_mime():
    assert _sniff_mime(PNG) == "image/png"
    assert _sniff_mime(b"\xff\xd8\xff\xe0" + b"\x00" * 20) == "image/jpeg"
    assert _sniff_mime(b"RIFF\x00\x00\x00\x00WEBP" + b"\x00" * 10) == "image/webp"
    assert _sniff_mime(b"MZ" + b"\x00" * 30) is None
    assert _sniff_mime(b"") is None


# ---- service ----


@pytest.mark.asyncio
async def test_generate_empty_prompt_rejected():
    svc = ImageService(_session())
    with pytest.raises(ImageServiceError):
        await svc.generate(uuid.uuid4(), "   ")


@pytest.mark.asyncio
async def test_generate_budget_exceeded():
    session = _session(scalar=20)  # daily count == limit
    svc = ImageService(session)
    with pytest.raises(ImageServiceError) as exc:
        await svc.generate(uuid.uuid4(), "a cat")
    assert exc.value.code == "IMAGE_LIMIT"


@pytest.mark.asyncio
async def test_generate_success_records_usage():
    session = _session(scalar=0)
    svc = ImageService(session)
    result = await svc.generate(uuid.uuid4(), "a cat", size="1024x1024")
    assert result["status"] == "ready"
    assert result["provider"] == "fake"
    # budget SELECT + INSERT generated_images + INSERT usage_ledger
    # (+ provider-resolution lookups: custom/byok/platform image models)
    assert session.execute.await_count >= 3
    session.commit.assert_awaited()


@pytest.mark.asyncio
async def test_generate_provider_failure_marks_failed():
    session = _session(scalar=0)
    svc = ImageService(session)
    with (
        patch(
            "app.application.image_service.FakeImageProvider.generate",
            new=AsyncMock(side_effect=RuntimeError("boom")),
        ),
        pytest.raises(ImageServiceError) as exc,
    ):
        await svc.generate(uuid.uuid4(), "a cat")
    assert exc.value.code == "GENERATION_FAILED"
    session.commit.assert_awaited()  # failed row still committed


@pytest.mark.asyncio
async def test_import_rejects_non_image():
    svc = ImageService(_session())
    with pytest.raises(ImageServiceError) as exc:
        await svc.import_upload(
            uuid.uuid4(), "evil.exe", "application/octet-stream", b"MZ" + b"\x00" * 40
        )
    assert exc.value.code == "UNSUPPORTED_TYPE"


@pytest.mark.asyncio
async def test_import_rejects_oversized():
    svc = ImageService(_session())
    with pytest.raises(ImageServiceError) as exc:
        await svc.import_upload(
            uuid.uuid4(), "big.png", "image/png", b"\x89PNG" + b"\x00" * (6 * 1024 * 1024)
        )
    assert exc.value.code == "FILE_TOO_LARGE"


@pytest.mark.asyncio
async def test_import_success():
    session = _session()
    svc = ImageService(session)
    result = await svc.import_upload(uuid.uuid4(), "photo.png", "image/png", PNG)
    assert result["status"] == "ready"
    assert result["mime"] == "image/png"


@pytest.mark.asyncio
async def test_attach_not_found():
    svc = ImageService(_session(first=None))
    with pytest.raises(ImageServiceError) as exc:
        await svc.attach(uuid.uuid4(), uuid.uuid4())
    assert exc.value.code == "NOT_FOUND"


@pytest.mark.asyncio
async def test_attach_already_attached_is_idempotent():
    media_id = uuid.uuid4()
    row = {
        "id": uuid.uuid4(),
        "status": "attached",
        "mime": "image/png",
        "image_data": PNG,
        "prompt": "cat",
        "attached_media_id": media_id,
    }
    svc = ImageService(_session(first=row))
    result = await svc.attach(row["id"], uuid.uuid4())
    assert result["duplicate"] is True
    assert result["mediaId"] == str(media_id)


@pytest.mark.asyncio
async def test_attach_ready_pushes_to_blog():
    row = {
        "id": uuid.uuid4(),
        "status": "ready",
        "mime": "image/png",
        "image_data": PNG,
        "prompt": "cat",
        "attached_media_id": None,
    }
    session = _session(first=row)
    svc = ImageService(session)
    with patch(
        "app.infrastructure.blog_client.BlogClient.import_media",
        new=AsyncMock(return_value={"media_id": str(uuid.uuid4()), "url": "https://cdn/x.png"}),
    ):
        result = await svc.attach(row["id"], uuid.uuid4(), post_id=uuid.uuid4())
    assert result["status"] == "attached"
    assert result["url"] == "https://cdn/x.png"
    session.commit.assert_awaited()


@pytest.mark.asyncio
async def test_attach_blog_failure_raises():
    row = {
        "id": uuid.uuid4(),
        "status": "ready",
        "mime": "image/png",
        "image_data": PNG,
        "prompt": "cat",
        "attached_media_id": None,
    }
    svc = ImageService(_session(first=row))
    with (
        patch(
            "app.infrastructure.blog_client.BlogClient.import_media",
            new=AsyncMock(side_effect=RuntimeError("blog down")),
        ),
        pytest.raises(ImageServiceError) as exc,
    ):
        await svc.attach(row["id"], uuid.uuid4())
    assert exc.value.code == "BLOG_IMPORT_FAILED"
