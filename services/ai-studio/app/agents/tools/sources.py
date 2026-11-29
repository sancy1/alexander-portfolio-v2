"""Source records + citation validation/rendering (S33).

Claim types (v2.1): verified_fact | sourced | model_explanation |
user_claim | unverified. Only ``sourced``/``verified_fact`` records may back
bracketed [n] citations in drafts — the validator rejects references to
source IDs that were never fetched (invented citations).
"""
from __future__ import annotations

import re
from dataclasses import dataclass
from datetime import datetime

CLAIM_TYPES = {"verified_fact", "sourced", "model_explanation", "user_claim", "unverified"}

_CITATION_RE = re.compile(r"\[(\d{1,3})\]")


@dataclass
class SourceRecord:
    position: int
    url: str
    title: str
    retrieved_at: datetime
    claim_type: str = "sourced"
    snippet: str = ""

    def __post_init__(self) -> None:
        if self.claim_type not in CLAIM_TYPES:
            raise ValueError(f"invalid claim_type: {self.claim_type}")


def validate_citations(text: str, sources: list[SourceRecord]) -> dict:
    """Find [n] references that point at non-existent sources.

    Returns {"valid": [...], "invented": [...], "uncited_sources": [...]}.
    """
    cited = {int(m.group(1)) for m in _CITATION_RE.finditer(text)}
    valid_ids = {s.position for s in sources}
    invented = sorted(cited - valid_ids)
    uncited = sorted(valid_ids - cited)
    return {
        "valid": sorted(cited & valid_ids),
        "invented": invented,
        "uncited_sources": uncited,
    }


def strip_invented_citations(text: str, invented: list[int]) -> str:
    """Remove [n] markers that reference unknown sources."""
    if not invented:
        return text
    pattern = re.compile(r"\[(" + "|".join(str(n) for n in invented) + r")\]")
    return pattern.sub("", text)


def render_sources_section(sources: list[SourceRecord]) -> str:
    """Markdown '## Sources' block appended to drafts."""
    if not sources:
        return ""
    lines = ["", "## Sources", ""]
    for s in sources:
        label = s.title or s.url
        lines.append(f"{s.position}. [{label}]({s.url})")
    return "\n".join(lines) + "\n"


def build_research_context(sources: list[SourceRecord], max_chars: int = 12000) -> str:
    """Prompt context block from fetched sources for the generation call."""
    if not sources:
        return ""
    parts = ["Research sources (cite as [n] where used):"]
    budget = max_chars
    for s in sources:
        snippet = (s.snippet or "")[:1500]
        block = f"[{s.position}] {s.title}\nURL: {s.url}\n{snippet}\n"
        if len(block) > budget:
            break
        parts.append(block)
        budget -= len(block)
    return "\n".join(parts)
