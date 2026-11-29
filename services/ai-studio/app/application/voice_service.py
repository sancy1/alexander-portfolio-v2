"""Voice-to-post service (S40) — transcription, structuring, draft handoff."""

from __future__ import annotations

import html
import os
import re
import uuid
from dataclasses import dataclass
from datetime import UTC, datetime, timedelta

import httpx
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.job_service import JobError, JobService
from app.core.logging import get_logger

logger = get_logger("app.voice")

MAX_AUDIO_BYTES = 25 * 1024 * 1024  # 25 MB
MAX_DURATION_SECONDS = 10 * 60  # 10 min
SHORT_AUDIO_SECONDS = 120  # ≤2 min → direct structured_html
DAILY_TRANSCRIBE_LIMIT = int(os.environ.get("VOICE_DAILY_LIMIT", "20"))
RETENTION_DAYS = int(os.environ.get("VOICE_RETENTION_DAYS", "30"))

ALLOWED_AUDIO = {
    "audio/mpeg",
    "audio/mp3",
    "audio/wav",
    "audio/x-wav",
    "audio/wave",
    "audio/mp4",
    "audio/m4a",
    "audio/x-m4a",
    "audio/ogg",
    "audio/webm",
    "video/mp4",
    "video/webm",  # browsers often send these containers
}

_FILLER_RE = re.compile(r"\b(um+|uh+|er+|ah+|like,|you know,|i mean,)\s*", re.IGNORECASE)
_WS_RE = re.compile(r"[ \t]+")


class VoiceServiceError(JobError):
    pass


@dataclass
class TranscriptResult:
    text: str
    language: str | None
    duration_seconds: int | None
    confidence: float | None
    provider: str
    model: str
    cost_usd: float


class TranscriptionProvider:
    name = "base"
    model = "base"

    async def transcribe(self, audio: bytes, filename: str, mime: str) -> TranscriptResult:
        raise NotImplementedError


class FakeTranscriptionProvider(TranscriptionProvider):
    name = "fake"
    model = "fake-whisper-1"

    async def transcribe(self, audio: bytes, filename: str, mime: str) -> TranscriptResult:
        return TranscriptResult(
            text=(
                "Um, so today I want to talk about building reliable AI pipelines. "
                "The key insight is that every stage needs a contract, a retry policy, "
                "and an audit trail. When those three things are in place, failures "
                "become debuggable instead of mysterious."
            ),
            language="en",
            duration_seconds=45,
            confidence=0.97,
            provider=self.name,
            model=self.model,
            cost_usd=0.0,
        )


class WhisperProvider(TranscriptionProvider):
    name = "openai"

    def __init__(self, api_key: str, model: str | None = None) -> None:
        self._api_key = api_key
        self.model = model or os.environ.get("WHISPER_MODEL", "whisper-1")

    async def transcribe(self, audio: bytes, filename: str, mime: str) -> TranscriptResult:
        async with httpx.AsyncClient(timeout=120.0) as client:
            resp = await client.post(
                "https://api.openai.com/v1/audio/transcriptions",
                headers={"Authorization": f"Bearer {self._api_key}"},
                files={"file": (filename, audio, mime)},
                data={"model": self.model, "response_format": "verbose_json"},
            )
        if resp.status_code != 200:
            raise VoiceServiceError(
                "TRANSCRIPTION_FAILED", f"whisper error {resp.status_code}", 502
            )
        data = resp.json()
        return TranscriptResult(
            text=data.get("text", ""),
            language=data.get("language"),
            duration_seconds=data.get("duration"),
            confidence=None,
            provider=self.name,
            model=self.model,
            cost_usd=round(len(audio) / 1_000_000 * 0.006, 6),  # ~$0.006/min approx
        )


def _provider() -> TranscriptionProvider:
    name = os.environ.get("VOICE_PROVIDER", "fake").lower()
    if name == "openai":
        key = os.environ.get("OPENAI_API_KEY")
        if not key:
            raise VoiceServiceError("NO_PROVIDER_KEY", "OPENAI_API_KEY not configured", 503)
        return WhisperProvider(key)
    return FakeTranscriptionProvider()


def sniff_audio(data: bytes) -> str | None:
    """Return canonical mime from magic bytes, or None."""
    if len(data) < 12:
        return None
    if (
        data[:3] == b"ID3"
        or data[:2] == b"\xff\xfb"
        or data[:2] == b"\xff\xf3"
        or data[:2] == b"\xff\xf2"
    ):
        return "audio/mpeg"
    if data[:4] == b"RIFF" and data[8:12] == b"WAVE":
        return "audio/wav"
    if data[:4] == b"OggS":
        return "audio/ogg"
    if data[4:8] == b"ftyp":
        return "audio/mp4"
    if data[:4] == b"\x1a\x45\xdf\xa3":
        return "audio/webm"
    return None


def remove_fillers(text_in: str) -> str:
    out = _FILLER_RE.sub("", text_in)
    out = _WS_RE.sub(" ", out)
    out = re.sub(r"\s+([,.!?;:])", r"\1", out)
    out = re.sub(r"^[\s,]+", "", out)  # leading comma left by "Um,"
    out = re.sub(r",\s*,", ",", out)  # doubled commas
    return out.strip()


def structure_transcript(transcript: str) -> str:
    """Heuristic transcript → semantic HTML (headings/paragraphs)."""
    paragraphs = [p.strip() for p in re.split(r"\n\s*\n|\.\s+(?=[A-Z])", transcript) if p.strip()]
    if not paragraphs:
        paragraphs = [transcript.strip()]
    parts: list[str] = []
    for i, p in enumerate(paragraphs):
        p = p.rstrip(".") + "."
        esc = html.escape(p)
        # Short opening paragraph → heading; rest → paragraphs.
        if i == 0 and len(p.split()) <= 12:
            parts.append(f"<h2>{esc}</h2>")
        else:
            parts.append(f"<p>{esc}</p>")
    return "\n".join(parts)


_COLS = (
    "id, user_id, status, filename, mime, size_bytes, duration_seconds, language, "
    "transcript, structured_html, confidence, provider, model, cost_usd, job_id, "
    "post_id, expires_at, created_at"
)


class VoiceService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def _check_quota(self, user_id: uuid.UUID) -> None:
        count = (
            await self._session.execute(
                text(
                    """
                    SELECT count(*) FROM ai_studio.voice_sessions
                    WHERE user_id = :uid AND created_at >= date_trunc('day', now())
                    """
                ),
                {"uid": user_id},
            )
        ).scalar() or 0
        if count >= DAILY_TRANSCRIBE_LIMIT:
            raise VoiceServiceError(
                "VOICE_LIMIT", f"daily transcription limit ({DAILY_TRANSCRIBE_LIMIT}) reached", 429
            )

    async def transcribe(
        self,
        user_id: uuid.UUID,
        filename: str,
        declared_mime: str,
        audio: bytes,
        remove_fillers_flag: bool = True,
    ) -> dict:
        if not audio:
            raise VoiceServiceError("EMPTY_AUDIO", "audio file is empty", 422)
        if len(audio) > MAX_AUDIO_BYTES:
            raise VoiceServiceError("AUDIO_TOO_LARGE", "audio exceeds 25MB limit", 413)
        sniffed = sniff_audio(audio)
        if sniffed is None:
            raise VoiceServiceError("UNSUPPORTED_AUDIO", "unrecognized audio format", 422)
        if (
            declared_mime
            and declared_mime not in ALLOWED_AUDIO
            and not declared_mime.startswith("audio/")
        ):
            raise VoiceServiceError("UNSUPPORTED_AUDIO", f"mime {declared_mime} not allowed", 422)

        await self._check_quota(user_id)
        provider = _provider()
        result = await provider.transcribe(audio, filename, sniffed)

        if result.duration_seconds and result.duration_seconds > MAX_DURATION_SECONDS:
            raise VoiceServiceError("AUDIO_TOO_LONG", "audio exceeds 10 minute limit", 422)

        transcript = remove_fillers(result.text) if remove_fillers_flag else result.text
        structured = (
            structure_transcript(transcript)
            if (result.duration_seconds is None or result.duration_seconds <= SHORT_AUDIO_SECONDS)
            else None
        )

        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    INSERT INTO ai_studio.voice_sessions
                        (user_id, filename, mime, size_bytes, duration_seconds, language,
                         transcript, structured_html, confidence, provider, model, cost_usd,
                         expires_at)
                    VALUES (:uid, :fn, :mime, :size, :dur, :lang, :tr, :html, :conf,
                            :prov, :model, :cost, :exp)
                    RETURNING {_COLS}
                    """
                    ),
                    {
                        "uid": user_id,
                        "fn": filename[:300],
                        "mime": sniffed,
                        "size": len(audio),
                        "dur": result.duration_seconds,
                        "lang": result.language,
                        "tr": transcript,
                        "html": structured,
                        "conf": result.confidence,
                        "prov": result.provider,
                        "model": result.model,
                        "cost": result.cost_usd,
                        "exp": datetime.now(UTC) + timedelta(days=RETENTION_DAYS),
                    },
                )
            )
            .mappings()
            .one()
        )
        # Metering: ledger entry for the transcription.
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.usage_ledger
                    (user_id, provider, model, prompt_tokens, completion_tokens,
                     total_tokens, cost_usd, source)
                VALUES (:uid, :prov, :model, 0, 0, 0, :cost, 'platform')
                """
            ),
            {
                "uid": user_id,
                "prov": f"voice:{result.provider}",
                "model": result.model,
                "cost": result.cost_usd,
            },
        )
        await self._session.commit()
        return self._view(row)

    async def get(self, user_id: uuid.UUID, session_id: uuid.UUID) -> dict:
        row = await self._fetch(user_id, session_id)
        return self._view(row)

    async def update_transcript(
        self, user_id: uuid.UUID, session_id: uuid.UUID, transcript: str
    ) -> dict:
        row = await self._fetch(user_id, session_id)
        if row["status"] != "ready":
            raise VoiceServiceError("NOT_EDITABLE", "session already converted", 409)
        structured = structure_transcript(transcript)
        await self._session.execute(
            text(
                "UPDATE ai_studio.voice_sessions SET transcript = :t, structured_html = :h, "
                "updated_at = now() WHERE id = :id"
            ),
            {"t": transcript, "h": structured, "id": session_id},
        )
        await self._session.commit()
        row["transcript"] = transcript
        row["structured_html"] = structured
        return self._view(row)

    async def to_draft(
        self,
        user_id: uuid.UUID,
        user_type: str,
        session_id: uuid.UUID,
        title: str | None = None,
    ) -> dict:
        """Structure the transcript into a generation job → S18 blog handoff."""
        row = await self._fetch(user_id, session_id)
        if row["status"] != "ready":
            raise VoiceServiceError("ALREADY_CONVERTED", "session already has a job", 409)
        transcript = row["transcript"] or ""
        if not transcript.strip():
            raise VoiceServiceError("EMPTY_TRANSCRIPT", "transcript is empty", 422)

        prompt = (
            "Turn the following voice transcript into a well-structured blog post. "
            "Use clear headings, short paragraphs, and preserve the speaker's voice. "
            "Do not add facts that are not in the transcript.\n\n"
            f"TRANSCRIPT:\n{transcript}"
        )
        jobs = JobService(self._session)
        job = await jobs.enqueue(
            user_id,
            prompt,
            user_type=user_type,
            title=title or f"Voice note {row['created_at']:%Y-%m-%d}",
        )
        await self._session.execute(
            text(
                "UPDATE ai_studio.voice_sessions SET status = 'converted', job_id = :jid, "
                "updated_at = now() WHERE id = :id"
            ),
            {"jid": job.id, "id": session_id},
        )
        await self._session.commit()
        return {"sessionId": str(session_id), "jobId": str(job.id), "status": "queued"}

    async def delete(self, user_id: uuid.UUID, session_id: uuid.UUID) -> None:
        row = await self._fetch(user_id, session_id)
        await self._session.execute(
            text("DELETE FROM ai_studio.voice_sessions WHERE id = :id"), {"id": row["id"]}
        )
        await self._session.commit()

    async def cleanup_expired(self) -> int:
        result = await self._session.execute(
            text("DELETE FROM ai_studio.voice_sessions WHERE expires_at <= now()")
        )
        await self._session.commit()
        return result.rowcount or 0

    async def _fetch(self, user_id: uuid.UUID, session_id: uuid.UUID):
        row = (
            (
                await self._session.execute(
                    text(
                        f"""
                    SELECT {_COLS} FROM ai_studio.voice_sessions
                    WHERE id = :id AND user_id = :uid
                    """
                    ),
                    {"id": session_id, "uid": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            raise VoiceServiceError("SESSION_NOT_FOUND", "voice session not found", 404)
        return row

    @staticmethod
    def _view(r) -> dict:
        return {
            "id": str(r["id"]),
            "status": r["status"],
            "filename": r["filename"],
            "mime": r["mime"],
            "sizeBytes": r["size_bytes"],
            "durationSeconds": r["duration_seconds"],
            "language": r["language"],
            "transcript": r["transcript"],
            "structuredHtml": r["structured_html"],
            "confidence": float(r["confidence"]) if r["confidence"] is not None else None,
            "provider": r["provider"],
            "model": r["model"],
            "costUsd": float(r["cost_usd"]),
            "jobId": str(r["job_id"]) if r["job_id"] else None,
            "postId": str(r["post_id"]) if r["post_id"] else None,
            "expiresAt": r["expires_at"].isoformat() if r["expires_at"] else None,
            "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
        }
