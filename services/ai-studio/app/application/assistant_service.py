"""Editor assistant actions (S34) — v2.1 §8.10.

Every action returns a *proposal* (revised text or diff) — never a silent
overwrite. The client decides whether to apply it.
"""

from __future__ import annotations

import difflib
import uuid

import structlog
from sqlalchemy.ext.asyncio import AsyncSession

from app.application.custom_provider_service import CustomProviderService
from app.application.model_router import ModelRouter
from app.core.config import get_settings

logger = structlog.get_logger("assistant")

# action -> (instruction, needs_selection)
ACTIONS: dict[str, tuple[str, bool]] = {
    "improve_section": (
        "Improve the writing quality of this section: clearer phrasing, stronger flow, more precise language. Keep the same meaning and approximate length.\n\nSection:\n{content}",
        False,
    ),
    "conclusion": (
        "Write a strong conclusion for this article that summarizes key points and gives the reader a clear takeaway.\n\nArticle:\n{content}",
        False,
    ),
    "code_example": (
        "Add or improve a code example that illustrates the concepts in this content. Use correct, runnable-looking syntax with brief explanations.\n\nContent:\n{content}",
        False,
    ),
    "engaging": (
        "Make this content more engaging: add hooks, vivid examples, and a more conversational tone while keeping it professional.\n\nContent:\n{content}",
        False,
    ),
    "related_topics": (
        "Suggest 5 related topics the reader might want to explore next, each with a one-sentence angle. Base them on this content.\n\nContent:\n{content}",
        False,
    ),
    "shorten_20": (
        "Shorten this content by approximately 20% while preserving all key information and structure.\n\nContent:\n{content}",
        False,
    ),
    "grammar_tone": (
        "Fix grammar, spelling, punctuation, and improve tone consistency. Do not change the meaning or structure.\n\nContent:\n{content}",
        False,
    ),
    "meta_description": (
        "Write an SEO meta description (max 155 characters) and 3-5 tags for this content. Output as: Description: ...\nTags: ...\n\nContent:\n{content}",
        False,
    ),
    "expand": (
        "Expand this content with more detail, examples, and explanation — roughly double the length while staying on-topic.\n\nContent:\n{content}",
        False,
    ),
    "simplify": (
        "Simplify this content for a general audience: shorter sentences, everyday words, no jargon. Keep the core message.\n\nContent:\n{content}",
        False,
    ),
    "technical_example": (
        "Add a technical deep-dive example with code or precise detail that demonstrates expertise.\n\nContent:\n{content}",
        False,
    ),
    "verify_claims": (
        "Review this content for factual claims that need verification. List each claim that should be checked, why, and what a reliable source would be. Do not invent sources.\n\nContent:\n{content}",
        False,
    ),
    "suggest_citations": (
        "Identify statements in this content that would benefit from a citation. For each, describe what kind of source would support it. Do not fabricate specific URLs or papers.\n\nContent:\n{content}",
        False,
    ),
    "faqs": (
        "Generate 5 frequently asked questions with concise answers based on this content.\n\nContent:\n{content}",
        False,
    ),
    "headings": (
        "Improve the heading structure: suggest better H2/H3 headings that are descriptive and SEO-friendly. Output the revised content with new headings.\n\nContent:\n{content}",
        False,
    ),
    "notes": (
        "Add inline editor notes ([NOTE: ...]) where the content could be improved, expanded, or needs a fact-check. Keep the original text intact.\n\nContent:\n{content}",
        False,
    ),
    "rewrite_for_audience": (
        "Rewrite this content for the target audience described below. Adjust vocabulary, depth, and examples accordingly.\n\nAudience: {audience}\n\nContent:\n{content}",
        False,
    ),
    "compare_versions": (
        "Compare these two versions and produce a merged best-of-both version, plus a short list of what changed and why.\n\nVersion A:\n{content}\n\nVersion B:\n{selection}",
        True,
    ),
    "social_summary": (
        "Write a social media summary (under 280 characters) and 3 hashtags for this content.\n\nContent:\n{content}",
        False,
    ),
    "newsletter_excerpt": (
        "Write a newsletter excerpt (2-3 paragraphs) that teases this content and encourages readers to click through.\n\nContent:\n{content}",
        False,
    ),
}


class AssistantError(Exception):
    def __init__(self, code: str, message: str, status: int = 400):
        super().__init__(message)
        self.code = code
        self.status = status


def list_actions() -> list[dict]:
    return [
        {"action": name, "needsSelection": needs_sel}
        for name, (_, needs_sel) in sorted(ACTIONS.items())
    ]


def _unified_diff(original: str, revised: str, label: str = "proposal") -> str:
    diff = difflib.unified_diff(
        original.splitlines(keepends=True),
        revised.splitlines(keepends=True),
        fromfile="current",
        tofile=label,
        n=3,
    )
    return "".join(diff)


class AssistantService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def assist(
        self,
        user_id: uuid.UUID,
        user_type: str,
        action: str,
        content: str,
        *,
        selection: str | None = None,
        audience: str | None = None,
    ) -> dict:
        if action not in ACTIONS:
            raise AssistantError("UNKNOWN_ACTION", f"unknown action '{action}'", 400)
        if not content or not content.strip():
            raise AssistantError("EMPTY_CONTENT", "content is required", 400)
        instruction, needs_selection = ACTIONS[action]
        if needs_selection and not selection:
            raise AssistantError("SELECTION_REQUIRED", f"action '{action}' requires selection", 400)

        prompt = instruction.format(
            content=content[:30000],
            selection=(selection or "")[:30000],
            audience=(audience or "general readers")[:500],
        )
        system_hint = (
            "You are an expert blog editor assistant. Return ONLY the proposed "
            "revision — no preamble, no explanation of what you did."
        )
        full_prompt = f"{system_hint}\n\n{prompt}"

        settings = get_settings()
        api_keys = {
            k: v
            for k, v in {
                "openai": settings.openai_api_key,
                "anthropic": settings.anthropic_api_key,
                "groq": settings.groq_api_key,
            }.items()
            if v
        }
        router = ModelRouter(
            self._session,
            api_keys=api_keys,
            user_id=user_id,
            custom_service=CustomProviderService(self._session),
            include_admin_models=(user_type == "admin"),
        )
        completion, entry = await router.generate(
            full_prompt, role="primary", max_tokens=4096, temperature=0.4
        )

        proposal = completion.text.strip()
        # Proposal-style actions return new text; compare_versions returns analysis.
        is_full_rewrite = action not in {
            "related_topics",
            "verify_claims",
            "suggest_citations",
            "faqs",
            "meta_description",
            "social_summary",
            "newsletter_excerpt",
            "notes",
            "compare_versions",
        }
        diff = _unified_diff(content, proposal) if is_full_rewrite else ""

        return {
            "action": action,
            "proposal": proposal,
            "diff": diff,
            "isFullRewrite": is_full_rewrite,
            "model": entry.model_name,
            "provider": entry.provider_name,
            "promptTokens": completion.prompt_tokens,
            "completionTokens": completion.completion_tokens,
        }
