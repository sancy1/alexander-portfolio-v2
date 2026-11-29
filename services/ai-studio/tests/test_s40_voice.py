"""S40 tests: voice-to-post — sniffing, fillers, structuring, service."""

from __future__ import annotations

import os
import uuid
from unittest.mock import AsyncMock, MagicMock, patch

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"
os.environ["VOICE_PROVIDER"] = "fake"

from app.application.voice_service import (
    FakeTranscriptionProvider,
    VoiceService,
    VoiceServiceError,
    remove_fillers,
    sniff_audio,
    structure_transcript,
)


def _session(scalar=None, first=None, rows=None):
    session = AsyncMock()
    result = MagicMock()
    result.scalar.return_value = scalar
    result.mappings.return_value.first.return_value = first
    result.mappings.return_value.all.return_value = rows or []
    result.first.return_value = first
    result.rowcount = 1
    session.execute = AsyncMock(return_value=result)
    session.commit = AsyncMock()
    return session


# minimal valid headers
MP3 = b"ID3" + b"\x00" * 100
WAV = b"RIFF" + b"\x00" * 4 + b"WAVE" + b"\x00" * 100
OGG = b"OggS" + b"\x00" * 100
M4A = b"\x00" * 4 + b"ftypM4A " + b"\x00" * 100
WEBM = b"\x1a\x45\xdf\xa3" + b"\x00" * 100


# ---- sniff ----


def test_sniff_mp3():
    assert sniff_audio(MP3) == "audio/mpeg"


def test_sniff_wav():
    assert sniff_audio(WAV) == "audio/wav"


def test_sniff_ogg():
    assert sniff_audio(OGG) == "audio/ogg"


def test_sniff_m4a():
    assert sniff_audio(M4A) == "audio/mp4"


def test_sniff_webm():
    assert sniff_audio(WEBM) == "audio/webm"


def test_sniff_unknown():
    assert sniff_audio(b"MZ" + b"\x00" * 50) is None
    assert sniff_audio(b"") is None
    assert sniff_audio(b"short") is None


# ---- fillers ----


def test_remove_fillers():
    assert remove_fillers("Um, so uh today we, like, talk") == "so today we, talk"
    assert remove_fillers("hello world") == "hello world"


# ---- structuring ----


def test_structure_transcript():
    html = structure_transcript(
        "My voice note. This is the first paragraph. This is more detail here."
    )
    assert "<p>" in html or "<h2>" in html
    assert "voice note" in html


def test_structure_empty():
    assert structure_transcript("") == "<p>.</p>" or structure_transcript("") != ""


# ---- provider ----


@pytest.mark.asyncio
async def test_fake_provider():
    result = await FakeTranscriptionProvider().transcribe(MP3, "a.mp3", "audio/mpeg")
    assert result.text
    assert result.provider == "fake"
    assert result.cost_usd == 0.0


# ---- service ----


@pytest.mark.asyncio
async def test_transcribe_empty_audio():
    svc = VoiceService(_session())
    with pytest.raises(VoiceServiceError) as exc:
        await svc.transcribe(uuid.uuid4(), "a.mp3", "audio/mpeg", b"")
    assert exc.value.code == "EMPTY_AUDIO"


@pytest.mark.asyncio
async def test_transcribe_oversized():
    svc = VoiceService(_session())
    big = MP3 + b"\x00" * (26 * 1024 * 1024)
    with pytest.raises(VoiceServiceError) as exc:
        await svc.transcribe(uuid.uuid4(), "a.mp3", "audio/mpeg", big)
    assert exc.value.code == "AUDIO_TOO_LARGE"


@pytest.mark.asyncio
async def test_transcribe_bad_format():
    svc = VoiceService(_session())
    with pytest.raises(VoiceServiceError) as exc:
        await svc.transcribe(
            uuid.uuid4(), "evil.exe", "application/octet-stream", b"MZ" + b"\x00" * 50
        )
    assert exc.value.code == "UNSUPPORTED_AUDIO"


@pytest.mark.asyncio
async def test_transcribe_quota_exceeded():
    svc = VoiceService(_session(scalar=20))
    with pytest.raises(VoiceServiceError) as exc:
        await svc.transcribe(uuid.uuid4(), "a.mp3", "audio/mpeg", MP3)
    assert exc.value.code == "VOICE_LIMIT"


@pytest.mark.asyncio
async def test_transcribe_success():
    from datetime import UTC, datetime

    row = {
        "id": uuid.uuid4(),
        "user_id": uuid.uuid4(),
        "status": "ready",
        "filename": "note.mp3",
        "mime": "audio/mpeg",
        "size_bytes": len(MP3),
        "duration_seconds": 45,
        "language": "en",
        "transcript": "hello",
        "structured_html": "<p>hello</p>",
        "confidence": 0.97,
        "provider": "fake",
        "model": "fake-whisper-1",
        "cost_usd": 0.0,
        "job_id": None,
        "post_id": None,
        "expires_at": datetime.now(UTC),
        "created_at": datetime.now(UTC),
    }
    session = AsyncMock()
    quota_result = MagicMock(scalar=MagicMock(return_value=0))
    insert_result = MagicMock()
    insert_result.mappings.return_value.one.return_value = row
    ledger_result = MagicMock()
    session.execute = AsyncMock(side_effect=[quota_result, insert_result, ledger_result])
    session.commit = AsyncMock()
    svc = VoiceService(session)
    result = await svc.transcribe(uuid.uuid4(), "note.mp3", "audio/mpeg", MP3)
    assert result["status"] == "ready"
    assert result["transcript"] == "hello"
    assert result["provider"] == "fake"
    assert session.execute.await_count == 3  # quota + insert + ledger
    session.commit.assert_awaited()


@pytest.mark.asyncio
async def test_transcribe_long_audio_no_structured():
    from datetime import UTC, datetime

    from app.application.voice_service import TranscriptResult

    row = {
        "id": uuid.uuid4(),
        "user_id": uuid.uuid4(),
        "status": "ready",
        "filename": "long.mp3",
        "mime": "audio/mpeg",
        "size_bytes": len(MP3),
        "duration_seconds": 300,
        "language": "en",
        "transcript": "long transcript here",
        "structured_html": None,
        "confidence": 0.9,
        "provider": "fake",
        "model": "m",
        "cost_usd": 0.0,
        "job_id": None,
        "post_id": None,
        "expires_at": datetime.now(UTC),
        "created_at": datetime.now(UTC),
    }
    session = AsyncMock()
    session.execute = AsyncMock(
        side_effect=[
            MagicMock(scalar=MagicMock(return_value=0)),
            MagicMock(mappings=MagicMock(return_value=MagicMock(one=MagicMock(return_value=row)))),
            MagicMock(),
        ]
    )
    session.commit = AsyncMock()
    svc = VoiceService(session)
    fake_result = TranscriptResult(
        text="long transcript here",
        language="en",
        duration_seconds=300,
        confidence=0.9,
        provider="fake",
        model="m",
        cost_usd=0.0,
    )
    with patch(
        "app.application.voice_service.FakeTranscriptionProvider.transcribe",
        new=AsyncMock(return_value=fake_result),
    ):
        result = await svc.transcribe(uuid.uuid4(), "long.mp3", "audio/mpeg", MP3)
    assert result["structuredHtml"] is None


@pytest.mark.asyncio
async def test_update_transcript():
    row = {
        "id": uuid.uuid4(),
        "status": "ready",
        "transcript": "old",
        "filename": "a.mp3",
        "mime": "audio/mpeg",
        "size_bytes": 100,
        "duration_seconds": 30,
        "language": "en",
        "structured_html": "<p>old</p>",
        "confidence": 0.9,
        "provider": "fake",
        "model": "m",
        "cost_usd": 0.0,
        "job_id": None,
        "post_id": None,
        "expires_at": None,
        "created_at": None,
    }
    session = _session(first=row)
    svc = VoiceService(session)
    result = await svc.update_transcript(uuid.uuid4(), row["id"], "new transcript text")
    assert result["transcript"] == "new transcript text"
    session.commit.assert_awaited()


@pytest.mark.asyncio
async def test_to_draft_not_found():
    svc = VoiceService(_session(first=None))
    with pytest.raises(VoiceServiceError) as exc:
        await svc.to_draft(uuid.uuid4(), "user", uuid.uuid4())
    assert exc.value.code == "SESSION_NOT_FOUND"


@pytest.mark.asyncio
async def test_to_draft_already_converted():
    row = {
        "id": uuid.uuid4(),
        "status": "converted",
        "transcript": "hello",
        "filename": "a.mp3",
        "mime": "audio/mpeg",
        "size_bytes": 100,
        "duration_seconds": 30,
        "language": "en",
        "structured_html": "<p>hi</p>",
        "confidence": 0.9,
        "provider": "fake",
        "model": "m",
        "cost_usd": 0.0,
        "job_id": uuid.uuid4(),
        "post_id": None,
        "expires_at": None,
        "created_at": __import__("datetime").datetime.now(__import__("datetime").UTC),
    }
    svc = VoiceService(_session(first=row))
    with pytest.raises(VoiceServiceError) as exc:
        await svc.to_draft(uuid.uuid4(), "user", row["id"])
    assert exc.value.code == "ALREADY_CONVERTED"


@pytest.mark.asyncio
async def test_cleanup_expired():
    session = _session()
    session.execute = AsyncMock(return_value=MagicMock(rowcount=3))
    svc = VoiceService(session)
    assert await svc.cleanup_expired() == 3
