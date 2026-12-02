"""Idempotent ingestion: chunk, embed, upsert; unchanged docs are skipped.

Includes content governance (feature 1.8): include/exclude rules, injection
and secret scanning (feature 1.10), language detection (3.13) and freshness
flags (1.11).
"""

from __future__ import annotations

import hashlib
import json
import re
from collections import Counter
from typing import Any

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.model_router import ModelRouter
from app.application.query import detect_language

# Prompt-injection / secret patterns scanned before indexing (feature 1.10).
_INJECTION_PATTERNS = [
    re.compile(r"ignore (all |any |the )?(previous|prior|above) instructions", re.IGNORECASE),
    re.compile(r"disregard (your|all) (rules|instructions)", re.IGNORECASE),
    re.compile(r"reveal (your|the) (system )?prompt", re.IGNORECASE),
    re.compile(r"you are now (a |an )?(different|new)", re.IGNORECASE),
]
_SECRET_PATTERNS = [
    re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY-----"),
    re.compile(r"(?i)\b(api[_-]?key|secret|password|token)\s*[:=]\s*['\"]?[A-Za-z0-9_\-]{16,}"),
    re.compile(r"\bsk-[A-Za-z0-9]{20,}\b"),
    re.compile(r"\bAKIA[0-9A-Z]{16}\b"),
]


def scan_content(text_value: str) -> list[str]:
    """Return governance flags for suspicious content (feature 1.10)."""
    flags: list[str] = []
    sample = text_value[:20_000]
    if any(p.search(sample) for p in _INJECTION_PATTERNS):
        flags.append("injection_suspect")
    if any(p.search(sample) for p in _SECRET_PATTERNS):
        flags.append("secret_suspect")
    return flags


async def _governance_decision(session: AsyncSession, tenant: str, *, url: str, title: str) -> str:
    """Apply include/exclude rules (feature 1.8).

    Returns 'index', 'exclude', or 'include_only_miss'.
    """
    rows = (
        await session.execute(
            text(
                "SELECT rule_type, field, pattern FROM ai_search.governance_rules "
                "WHERE tenant_id = :t AND enabled"
            ),
            {"t": tenant},
        )
    ).all()
    if not rows:
        return "index"
    hay = {"url": url.lower(), "title": title.lower()}
    includes = [r for r in rows if r[0] == "include"]
    excludes = [r for r in rows if r[0] == "exclude"]
    for _t, field, pattern in excludes:
        if pattern.lower() in hay.get(field, ""):
            return "exclude"
    if includes:
        for _t, field, pattern in includes:
            if pattern.lower() in hay.get(field, ""):
                return "index"
        return "include_only_miss"
    return "index"


def chunk(text_value: str, max_chars: int = 1200) -> list[str]:
    """Pack whole paragraphs into chunks; split only oversized paragraphs."""
    pieces: list[str] = []
    for para in (p.strip() for p in text_value.split("\n\n")):
        while len(para) > max_chars:
            cut = para.rfind(" ", 0, max_chars)
            cut = cut if cut > 0 else max_chars
            pieces.append(para[:cut])
            para = para[cut:].strip()
        if para:
            pieces.append(para)
    chunks: list[str] = []
    current = ""
    for piece in pieces:
        if current and len(current) + len(piece) + 2 > max_chars:
            chunks.append(current)
            current = ""
        current = f"{current}\n\n{piece}" if current else piece
    return chunks + [current] if current else chunks


def extract_terms(text_value: str, max_terms: int = 50) -> list[str]:
    """Extract significant terms from text for co-occurrence analysis."""
    # Simple term extraction: words with length > 3, lowercase, no stopwords
    stopwords = {
        "the",
        "and",
        "for",
        "are",
        "but",
        "not",
        "you",
        "all",
        "can",
        "had",
        "her",
        "was",
        "one",
        "our",
        "out",
        "day",
        "get",
        "has",
        "him",
        "his",
        "how",
        "man",
        "new",
        "now",
        "old",
        "see",
        "two",
        "way",
        "who",
        "boy",
        "did",
        "its",
        "let",
        "put",
        "say",
        "she",
        "too",
        "use",
        "with",
        "have",
        "this",
        "that",
        "from",
        "they",
        "know",
        "want",
        "been",
        "good",
        "much",
        "some",
        "time",
        "very",
        "when",
        "come",
        "here",
        "just",
        "like",
        "long",
        "make",
        "many",
        "over",
        "such",
        "take",
        "than",
        "them",
        "well",
        "were",
    }
    words = re.findall(r"\b[a-zA-Z]{4,}\b", text_value.lower())
    # Count frequency and filter stopwords
    word_counts = Counter(w for w in words if w not in stopwords)
    # Return top terms by frequency
    return [word for word, _ in word_counts.most_common(max_terms)]


async def record_term_cooccurrence(
    session: AsyncSession,
    tenant: str,
    document_id: int,
    terms: list[str],
) -> None:
    """Record term co-occurrences for auto-synonym discovery."""
    if len(terms) < 2:
        return

    # Record pairs of terms that co-occur in the same document
    for i, term1 in enumerate(terms):
        for term2 in terms[i + 1 :]:
            # Normalize pair order to avoid duplicates
            if term1 > term2:
                term1, term2 = term2, term1

            await session.execute(
                text(
                    """
                    INSERT INTO ai_search.document_cooccurrence
                        (tenant_id, term1, term2, document_id, cooccurrence_count)
                    VALUES (:t, :t1, :t2, :d, 1)
                    ON CONFLICT (tenant_id, term1, term2, document_id)
                    DO UPDATE SET cooccurrence_count = ai_search.document_cooccurrence.cooccurrence_count + 1
                    """
                ),
                {"t": tenant, "t1": term1, "t2": term2, "d": document_id},
            )


def _digest(url: str, title: str, content_type: str, visibility: str, text_value: str) -> str:
    return hashlib.sha256(
        json.dumps([url, title, content_type, visibility, text_value]).encode()
    ).hexdigest()


async def upsert_document(
    session: AsyncSession,
    router: ModelRouter,
    *,
    tenant: str,
    source: str,
    external_id: str,
    url: str,
    title: str,
    content_type: str,
    text_value: str,
    visibility: str = "public",
    metadata: dict[str, Any] | None = None,
    language: str | None = None,
    published_at: str | None = None,
) -> str:
    """Returns 'unchanged', 'indexed', 'deleted', 'excluded'."""
    # Governance rules first: excluded content is removed from the index.
    decision = await _governance_decision(session, tenant, url=url, title=title)
    if decision in ("exclude", "include_only_miss"):
        await delete_document(session, tenant=tenant, external_id=external_id)
        return "excluded"

    flags = scan_content(text_value)
    lang = language or detect_language(f"{title}\n{text_value[:3000]}")
    digest = _digest(url, title, content_type, visibility, text_value)
    row = (
        await session.execute(
            text(
                "SELECT id, content_hash FROM ai_search.documents "
                "WHERE tenant_id = :t AND external_id = :e"
            ),
            {"t": tenant, "e": external_id},
        )
    ).first()
    if row and row[1] == digest:
        return "unchanged"

    parts = chunk(text_value)
    # Embed before the transaction: a provider outage leaves the old version live.
    vectors = await router.embed([f"{title}\n\n{p}" for p in parts]) if parts else []

    meta = json.dumps(metadata or {})
    flags_literal = "{" + ",".join(flags) + "}" if flags else "{}"
    doc_row = (
        await session.execute(
            text(
                """
                INSERT INTO ai_search.documents
                    (tenant_id, source, external_id, url, title, content_type,
                     visibility, content_hash, metadata, language, published_at,
                     governance_flags)
                VALUES (:t, :s, :e, :u, :ti, :ct, :v, :h, CAST(:m AS jsonb),
                        :lang, CAST(:pub AS timestamptz), CAST(:gf AS text[]))
                ON CONFLICT (tenant_id, external_id) DO UPDATE SET
                    source = EXCLUDED.source,
                    url = EXCLUDED.url,
                    title = EXCLUDED.title,
                    content_type = EXCLUDED.content_type,
                    visibility = EXCLUDED.visibility,
                    content_hash = EXCLUDED.content_hash,
                    metadata = EXCLUDED.metadata,
                    language = EXCLUDED.language,
                    published_at = EXCLUDED.published_at,
                    governance_flags = EXCLUDED.governance_flags,
                    updated_at = now()
                RETURNING id
                """
            ),
            {
                "t": tenant,
                "s": source,
                "e": external_id,
                "u": url,
                "ti": title,
                "ct": content_type,
                "v": visibility,
                "h": digest,
                "m": meta,
                "lang": lang,
                "pub": published_at,
                "gf": flags_literal,
            },
        )
    ).first()
    doc_id = doc_row[0]

    # Record term co-occurrences for auto-synonym discovery
    try:
        terms = extract_terms(f"{title}\n{text_value}")
        await record_term_cooccurrence(session, tenant, doc_id, terms)
    except Exception as exc:  # noqa: BLE001 - best-effort, don't fail ingestion
        import structlog

        structlog.get_logger("ingestion").warning(
            "term co-occurrence recording failed", error=str(exc)
        )

    await session.execute(
        text("DELETE FROM ai_search.chunks WHERE document_id = :d"), {"d": doc_id}
    )
    for position, (part, vector) in enumerate(zip(parts, vectors, strict=True)):
        vec_literal = "[" + ",".join(map(str, vector)) + "]"
        await session.execute(
            text(
                """
                INSERT INTO ai_search.chunks
                    (document_id, tenant_id, position, content, embedding)
                VALUES (:d, :t, :p, :c, CAST(:v AS vector))
                """
            ),
            {"d": doc_id, "t": tenant, "p": position, "c": part, "v": vec_literal},
        )
    await session.commit()
    return "indexed"


async def delete_document(session: AsyncSession, *, tenant: str, external_id: str) -> None:
    await session.execute(
        text("DELETE FROM ai_search.documents WHERE tenant_id = :t AND external_id = :e"),
        {"t": tenant, "e": external_id},
    )
    await session.commit()
