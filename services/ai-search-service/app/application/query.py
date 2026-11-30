"""Query understanding: normalisation, synonyms, intent, context resolution.

Heuristic-first so search works without a model; a cheap chat-role model can
refine intent when configured. Identity/permissions never come from here.
"""

from __future__ import annotations

import re
from dataclasses import dataclass
from typing import Literal

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

Intent = Literal["search", "chat", "clarify", "action"]

_WS = re.compile(r"\s+")
_PUNCT = re.compile(r"[^\w\s'-]")

# Anaphora / follow-up markers that need the previous turn to resolve.
_FOLLOWUP_RE = re.compile(
    r"^(and |but |so |what about |how about |why |when |where |which |"
    r"it\b|that\b|this\b|those\b|them\b|he\b|she\b|they\b|its\b|"
    r"more\b|another\b|also\b|too\b|same\b|other\b)",
    re.IGNORECASE,
)

# Vague openers that usually need clarification before retrieval.
_VAGUE_RE = re.compile(
    r"^(hi|hello|hey|help|hey there|good (morning|afternoon|evening))\b[.!? ]*$",
    re.IGNORECASE,
)

# Action-ish verbs that suggest the visitor wants something done, not read.
_ACTION_RE = re.compile(
    r"\b(book|buy|order|purchase|subscribe|sign ?up|register|reserve|"
    r"cancel|delete|remove|update|change|edit|send|email|contact|call|"
    r"schedule|book a|make a|create|add|pay|checkout)\b",
    re.IGNORECASE,
)


@dataclass(frozen=True)
class UnderstoodQuery:
    raw: str
    normalized: str
    expanded: str
    intent: Intent
    resolved: str  # context-resolved form used for retrieval
    needs_clarification: bool
    clarification_prompt: str | None
    entities: dict[str, list[str]]  # feature 2.5: subject, price, date, code, quoted
    language: str = "en"  # feature 3.13: detected query language


def normalize(query: str) -> str:
    q = _PUNCT.sub(" ", query.lower())
    return _WS.sub(" ", q).strip()


async def load_synonyms(session: AsyncSession, tenant: str) -> dict[str, list[str]]:
    rows = (
        await session.execute(
            text(
                "SELECT term, expansion FROM ai_search.query_synonyms "
                "WHERE tenant_id = :t AND enabled"
            ),
            {"t": tenant},
        )
    ).all()
    return {r[0].lower(): list(r[1]) for r in rows}


def expand(normalized: str, synonyms: dict[str, list[str]]) -> str:
    """Append synonym expansions for whole-word matches."""
    extra: list[str] = []
    for term, expansions in synonyms.items():
        if re.search(rf"\b{re.escape(term)}\b", normalized):
            extra.extend(expansions)
    if not extra:
        return normalized
    return f"{normalized} {' '.join(dict.fromkeys(extra))}"


def detect_intent(normalized: str, raw: str) -> Intent:
    if _VAGUE_RE.match(raw.strip()):
        return "clarify"
    if _ACTION_RE.search(normalized):
        return "action"
    return "chat" if len(normalized.split()) <= 12 else "search"


def resolve_context(resolved: str, history: list[dict[str, str]]) -> str:
    """Rewrite short/anaphoric follow-ups using the last user message."""
    if not history:
        return resolved
    last_user = next((h["content"] for h in reversed(history) if h["role"] == "user"), None)
    if not last_user:
        return resolved
    words = resolved.split()
    if _FOLLOWUP_RE.match(resolved) or len(words) <= 4:
        # "what about pricing?" -> keep the new part, prepend topic from last turn
        topic = last_user.strip().rstrip("?")
        if len(topic) > 120:
            topic = topic[:120]
        return f"{topic} {resolved}".strip()
    return resolved


def clarification_prompt_for(raw: str) -> str:
    return (
        "Happy to help! Could you tell me a bit more about what you're looking "
        "for? For example a topic, product, or question from the site."
    )


# ---- entity extraction (feature 2.5) ----
_PRICE_RE = re.compile(
    r"(?:[$€£]\s?\d[\d,]*(?:\.\d+)?|\b\d[\d,]*(?:\.\d+)?\s?(?:usd|eur|gbp|naira|ngn)\b)", re.IGNORECASE
)
_DATE_RE = re.compile(
    r"\b(\d{4}-\d{2}-\d{2}|\d{1,2}/\d{1,2}/\d{2,4}|(?:jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\s+\d{1,2}(?:st|nd|rd|th)?(?:,?\s+\d{4})?)\b",
    re.IGNORECASE,
)
_CODE_RE = re.compile(r"\b(?=[A-Z0-9-]*\d)(?=[A-Z0-9-]*[A-Z])[A-Z0-9]{3,}(?:-[A-Z0-9]+)*\b")
_QUOTED_RE = re.compile(r'"([^"]{2,80})"|\'([^\']{2,80})\'')
_LEVEL_RE = re.compile(
    r"\b(beginner|intermediate|advanced|expert|entry[- ]level|senior|junior)\b", re.IGNORECASE
)


def extract_entities(text: str) -> dict[str, list[str]]:
    """Pull structured entities out of the raw query (feature 2.5)."""
    entities: dict[str, list[str]] = {}
    prices = _PRICE_RE.findall(text)
    if prices:
        entities["price"] = prices[:5]
    dates = _DATE_RE.findall(text)
    if dates:
        entities["date"] = [d if isinstance(d, str) else d[0] for d in dates][:5]
    codes = [c for c in _CODE_RE.findall(text) if any(ch.isdigit() for ch in c)]
    if codes:
        entities["code"] = codes[:5]
    quoted = [a or b for a, b in _QUOTED_RE.findall(text)]
    if quoted:
        entities["quoted"] = quoted[:5]
    levels = _LEVEL_RE.findall(text)
    if levels:
        entities["level"] = [l.lower() for l in levels][:3]
    return entities


# ---- language detection (feature 3.13) ----
# Stopword-based heuristic; good enough to pick a text-search config and
# filter documents.language. Embeddings carry cross-lingual meaning anyway.
_LANG_STOPWORDS = {
    "en": {"the", "and", "is", "are", "what", "how", "for", "with", "you", "your"},
    "fr": {"le", "la", "les", "des", "est", "sont", "pour", "avec", "vous", "votre", "une", "un"},
    "es": {"el", "la", "los", "las", "es", "son", "para", "con", "usted", "una", "un"},
    "de": {"der", "die", "das", "und", "ist", "sind", "für", "mit", "sie", "ein", "eine"},
    "pt": {"o", "a", "os", "as", "é", "são", "para", "com", "você", "uma", "um"},
}


def detect_language(text: str) -> str:
    words = set(re.findall(r"[a-zà-ÿ']+", text.lower()))
    if not words:
        return "en"
    best, best_score = "en", 0
    for lang, stops in _LANG_STOPWORDS.items():
        score = len(words & stops)
        if score > best_score:
            best, best_score = lang, score
    return best


async def understand(
    session: AsyncSession,
    *,
    tenant: str,
    query: str,
    history: list[dict[str, str]] | None = None,
) -> UnderstoodQuery:
    """Full pipeline: normalize -> synonyms -> intent -> context resolution."""
    normalized = normalize(query)
    synonyms = await load_synonyms(session, tenant)
    expanded = expand(normalized, synonyms)
    intent = detect_intent(normalized, query)

    if intent == "clarify":
        return UnderstoodQuery(
            raw=query,
            normalized=normalized,
            expanded=expanded,
            intent=intent,
            resolved=normalized,
            needs_clarification=True,
            clarification_prompt=clarification_prompt_for(query),
            entities=extract_entities(query),
            language=detect_language(query),
        )

    resolved = resolve_context(normalized, history or [])
    return UnderstoodQuery(
        raw=query,
        normalized=normalized,
        expanded=expanded,
        intent=intent,
        resolved=resolved,
        needs_clarification=False,
        clarification_prompt=None,
        entities=extract_entities(query),
        language=detect_language(query),
    )
