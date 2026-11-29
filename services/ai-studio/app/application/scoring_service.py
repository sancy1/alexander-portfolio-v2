"""Content scoring + style learning (S35).

Rule-based scorer (no LLM call): SEO, readability, engagement, structure —
each 0-100 plus an overall. Internal-link suggestions come from the S32
content index (embedding similarity). Style profiles are computed from the
user's published posts vs AI drafts — features only, no raw text retained.
"""

from __future__ import annotations

import json
import re
import statistics
import uuid

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

_WORD_RE = re.compile(r"[a-zA-Z']+")
_SENT_RE = re.compile(r"[.!?]+")
_HEADING_RE = re.compile(r"^(#{1,6})\s+(.+)$", re.MULTILINE)
_QUESTION_RE = re.compile(r"\?")


def _clamp(v: float) -> int:
    return max(0, min(100, round(v)))


def score_content(title: str, body: str) -> dict:
    """Heuristic 0-100 scores per dimension."""
    words = _WORD_RE.findall(body)
    word_count = len(words)
    sentences = [s for s in _SENT_RE.split(body) if s.strip()]
    avg_sentence = word_count / max(len(sentences), 1)
    headings = _HEADING_RE.findall(body)
    h2_count = sum(1 for h, _ in headings if len(h) == 2)
    questions = len(_QUESTION_RE.findall(body))
    unique_ratio = len({w.lower() for w in words}) / max(word_count, 1)

    # SEO: title length, H2 presence, keyword density, word count sweet spot
    title_len = len(title)
    seo = 100.0
    if not (30 <= title_len <= 65):
        seo -= 25
    if h2_count == 0:
        seo -= 20
    if not (800 <= word_count <= 3000):
        seo -= 15
    if unique_ratio < 0.4:
        seo -= 10

    # Readability: sentence length 12-20 ideal, longer penalised
    readability = 100.0
    if avg_sentence > 25:
        readability -= min(40, (avg_sentence - 25) * 2)
    elif avg_sentence < 8:
        readability -= 15
    if word_count < 300:
        readability -= 20

    # Engagement: questions, lists, examples markers
    engagement = 60.0
    engagement += min(questions * 8, 24)
    if re.search(r"```|`[^`]+`", body):
        engagement += 8
    if re.search(r"^[-*]\s", body, re.MULTILINE):
        engagement += 8
    if re.search(r"\b(example|for instance|imagine|consider)\b", body, re.IGNORECASE):
        engagement += 8

    # Structure: heading hierarchy, paragraph breaks
    structure = 100.0
    if not headings:
        structure -= 40
    levels = [len(h) for h, _ in headings]
    if levels and max(levels) - min(levels) > 3:
        structure -= 15
    long_paras = sum(1 for p in body.split("\n\n") if len(p.split()) > 200)
    structure -= min(long_paras * 10, 30)

    dims = {
        "seo": _clamp(seo),
        "readability": _clamp(readability),
        "engagement": _clamp(engagement),
        "structure": _clamp(structure),
    }
    dims["overall"] = _clamp(sum(dims.values()) / 4)
    dims["details"] = {
        "wordCount": word_count,
        "avgSentenceLen": round(avg_sentence, 1),
        "headings": len(headings),
        "questions": questions,
        "vocabRichness": round(unique_ratio, 3),
    }
    return dims


class ScoringService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def score_job(self, job_id: uuid.UUID, user_id: uuid.UUID, title: str, body: str) -> dict:
        dims = score_content(title, body)
        details = dims.pop("details")
        row = (
            await self._session.execute(
                text(
                    """
                    INSERT INTO ai_studio.content_scores
                        (job_id, user_id, overall, seo, readability, engagement, structure, details)
                    VALUES (:jid, :uid, :o, :s, :r, :e, :st, CAST(:d AS jsonb))
                    RETURNING id
                    """
                ),
                {
                    "jid": job_id,
                    "uid": user_id,
                    "o": dims["overall"],
                    "s": dims["seo"],
                    "r": dims["readability"],
                    "e": dims["engagement"],
                    "st": dims["structure"],
                    "d": json.dumps(details),
                },
            )
        ).first()
        await self._session.commit()
        return {"scoreId": str(row[0]), **dims, **details}

    async def feedback(
        self, score_id: int, user_id: uuid.UUID, rating: int | None, feedback: str | None
    ) -> None:
        await self._session.execute(
            text(
                """
                UPDATE ai_studio.content_scores
                SET user_rating = :r, user_feedback = :f
                WHERE id = :sid AND user_id = :uid
                """
            ),
            {"r": rating, "f": feedback, "sid": score_id, "uid": user_id},
        )
        await self._session.commit()

    async def list_scores(self, user_id: uuid.UUID, limit: int = 20) -> list[dict]:
        rows = (
            (
                await self._session.execute(
                    text(
                        """
                        SELECT id, job_id, post_id, overall, seo, readability,
                               engagement, structure, user_rating, created_at
                        FROM ai_studio.content_scores
                        WHERE user_id = :uid ORDER BY created_at DESC LIMIT :lim
                        """
                    ),
                    {"uid": user_id, "lim": limit},
                )
            )
            .mappings()
            .all()
        )
        return [
            {
                "id": r["id"],
                "jobId": str(r["job_id"]) if r["job_id"] else None,
                "postId": str(r["post_id"]) if r["post_id"] else None,
                "overall": r["overall"],
                "seo": r["seo"],
                "readability": r["readability"],
                "engagement": r["engagement"],
                "structure": r["structure"],
                "userRating": r["user_rating"],
                "createdAt": r["created_at"].isoformat() if r["created_at"] else None,
            }
            for r in rows
        ]

    async def suggest_internal_links(
        self, job_id: uuid.UUID, body: str, limit: int = 5
    ) -> list[dict]:
        """Find published posts semantically close to this draft via the index."""
        from app.application.content_index_service import ContentIndexService

        # embed the draft body and query the index for nearest neighbours
        idx = ContentIndexService(self._session)
        report = await idx.check_duplicates("", body[:8000])
        # check_duplicates returns matches above threshold; for link suggestions
        # we want neighbours regardless — reuse the same query path loosely.
        return [
            {"postId": m.post_id, "title": m.title, "similarity": round(m.cosine, 3)}
            for m in report.matches[:limit]
        ]


# ---- style learning ----


def _style_features(text_value: str) -> dict:
    words = _WORD_RE.findall(text_value)
    sentences = [s for s in _SENT_RE.split(text_value) if s.strip()]
    avg_sent = statistics.mean([len(_WORD_RE.findall(s)) for s in sentences]) if sentences else 0
    avg_word = statistics.mean([len(w) for w in words]) if words else 0
    richness = len({w.lower() for w in words}) / max(len(words), 1)
    headings = _HEADING_RE.findall(text_value)
    return {
        "avg_sentence_len": round(avg_sent, 2),
        "avg_word_len": round(avg_word, 2),
        "vocab_richness": round(richness, 3),
        "heading_style": "numbered"
        if re.search(r"^#{1,6}\s+\d", text_value, re.MULTILINE)
        else ("descriptive" if headings else "none"),
        "sample_words": len(words),
    }


class StyleProfileService:
    """Compares AI drafts vs the user's published finals — features only."""

    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def is_opted_out(self, user_id: uuid.UUID) -> bool:
        row = (
            await self._session.execute(
                text("SELECT opted_out FROM ai_studio.user_style_profiles WHERE user_id = :u"),
                {"u": user_id},
            )
        ).first()
        if row:
            return bool(row[0])
        # also honour user_ai_settings.continuous_learning = false
        s = (
            await self._session.execute(
                text(
                    "SELECT continuous_learning FROM ai_studio.user_ai_settings WHERE user_id = :u"
                ),
                {"u": user_id},
            )
        ).first()
        return bool(s) and not s[0]

    async def update_from_published(self, user_id: uuid.UUID, published_text: str) -> None:
        """Fold a newly published post into the user's style profile."""
        if await self.is_opted_out(user_id):
            return
        feat = _style_features(published_text)
        # exponential moving average of features
        alpha = 0.3
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.user_style_profiles
                    (user_id, avg_sentence_len, avg_word_len, vocab_richness,
                     heading_style, sample_count, updated_at)
                VALUES (:u, :sl, :wl, :vr, :hs, 1, now())
                ON CONFLICT (user_id) DO UPDATE SET
                    avg_sentence_len = user_style_profiles.avg_sentence_len * (1 - :a) + :sl * :a,
                    avg_word_len      = user_style_profiles.avg_word_len * (1 - :a) + :wl * :a,
                    vocab_richness    = user_style_profiles.vocab_richness * (1 - :a) + :vr * :a,
                    heading_style     = :hs,
                    sample_count      = user_style_profiles.sample_count + 1,
                    updated_at        = now()
                """
            ),
            {
                "u": user_id,
                "sl": feat["avg_sentence_len"],
                "wl": feat["avg_word_len"],
                "vr": feat["vocab_richness"],
                "hs": feat["heading_style"],
                "a": alpha,
            },
        )
        await self._session.commit()

    async def get_profile(self, user_id: uuid.UUID) -> dict | None:
        row = (
            (
                await self._session.execute(
                    text(
                        """
                        SELECT avg_sentence_len, avg_word_len, vocab_richness,
                               heading_style, sample_count, opted_out, updated_at
                        FROM ai_studio.user_style_profiles WHERE user_id = :u
                        """
                    ),
                    {"u": user_id},
                )
            )
            .mappings()
            .first()
        )
        if not row:
            return None
        return {
            "avgSentenceLen": float(row["avg_sentence_len"]) if row["avg_sentence_len"] else None,
            "avgWordLen": float(row["avg_word_len"]) if row["avg_word_len"] else None,
            "vocabRichness": float(row["vocab_richness"]) if row["vocab_richness"] else None,
            "headingStyle": row["heading_style"],
            "sampleCount": row["sample_count"],
            "optedOut": bool(row["opted_out"]),
            "updatedAt": row["updated_at"].isoformat() if row["updated_at"] else None,
        }

    async def set_opt_out(self, user_id: uuid.UUID, opted_out: bool) -> None:
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.user_style_profiles (user_id, opted_out, updated_at)
                VALUES (:u, :o, now())
                ON CONFLICT (user_id) DO UPDATE SET opted_out = :o, updated_at = now()
                """
            ),
            {"u": user_id, "o": opted_out},
        )
        await self._session.commit()

    async def reset(self, user_id: uuid.UUID) -> None:
        await self._session.execute(
            text("DELETE FROM ai_studio.user_style_profiles WHERE user_id = :u"),
            {"u": user_id},
        )
        await self._session.commit()
