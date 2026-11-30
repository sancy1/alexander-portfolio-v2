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
    "portfolio_section": (
        (
            "You are a portfolio content writer for a developer's public community record. "
            "Generate a JSON array of up to 12 portfolio entries. Each entry is an object with keys: "
            "title (string, required, max 160 chars), subtitle (string or null, max 180), "
            "description (string or null, max 3000), tags (comma-separated string or null, max 500), "
            "url (https URL or null), extra (object or null). "
            "Return ONLY valid JSON — no markdown fences, no commentary. "
            "Use only facts present in the input; never invent employers, dates, degrees, "
            "awards, metrics, or links. Keep entries generic rather than fabricating details.\n\nInput:\n{content}"
        ),
        False,
    ),
    "portfolio_full": (
        (
            "You are a portfolio content writer for a developer's public community record. "
            "Generate a complete portfolio as a JSON object mapping section names to arrays of entries. "
            "Allowed sections: about, projects, interest, resume, experience, technology, awards, "
            "certifications, contact, now. Each entry object has keys: title (string, required, max 160), "
            "subtitle (string or null, max 180), description (string or null, max 3000), "
            "tags (comma-separated string or null, max 500), url (https URL or null), extra (object or null). "
            "Return ONLY valid JSON — no markdown fences, no commentary. "
            "Use only facts present in the input; never invent employers, dates, degrees, "
            "awards, metrics, or links. Fill only sections supported by the input material. "
            "The 'now' section holds at most one entry describing what the member is currently "
            "working on; emit it only when the input mentions current work, otherwise omit it. "
            "The input below contains the member's profile summary and writer brief.\n\nInput:\n{content}"
        ),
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
            "portfolio_section",
            "portfolio_full",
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

    # ---------- conversational blog brief (lazy-mode generation) ----------

    _BRIEF_PROMPT = """You are a blog planning assistant. The user describes a blog post idea in free text. Turn it into a structured brief.

User idea:
{idea}

{extra}

Respond with ONLY a JSON object (no markdown fences, no commentary) matching this schema:
{{
  "title": "compelling blog title (max 90 chars)",
  "topic": "one-sentence topic summary",
  "audience": "target reader description",
  "tone": "tone of voice (e.g. professional, casual, technical)",
  "keywords": ["5-8 SEO keywords/phrases"],
  "outline": ["6-10 section headings in order"],
  "imagePrompt": "detailed prompt for a cover image illustration (no text in image)",
  "suggestedRole": "primary"
}}"""

    async def blog_brief(
        self,
        user_id: uuid.UUID,
        user_type: str,
        idea: str,
        *,
        audience: str | None = None,
        tone: str | None = None,
        correlation_id: uuid.UUID | None = None,
    ) -> dict:
        """Free-text idea → structured blog brief via the text model router.

        Powers the 'describe it and let AI do the rest' flow: the client can
        either show the brief for editing or pass create_job=True to enqueue
        generation directly.
        """
        import json as _json

        idea = (idea or "").strip()
        if not idea:
            raise AssistantError("EMPTY_IDEA", "idea is required", 400)
        if len(idea) > 5000:
            raise AssistantError("IDEA_TOO_LONG", "idea exceeds 5000 chars", 400)

        extra_parts = []
        if audience:
            extra_parts.append(f"Preferred audience: {audience[:500]}")
        if tone:
            extra_parts.append(f"Preferred tone: {tone[:200]}")
        extra = "\n".join(extra_parts) if extra_parts else ""

        prompt = self._BRIEF_PROMPT.format(idea=idea[:5000], extra=extra)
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
            prompt, role="primary", max_tokens=2048, temperature=0.5
        )

        raw = completion.text.strip()
        # Tolerate ```json fences some models add despite instructions.
        if raw.startswith("```"):
            raw = raw.split("\n", 1)[-1].rsplit("```", 1)[0].strip()
        try:
            brief = _json.loads(raw)
        except _json.JSONDecodeError as exc:
            raise AssistantError(
                "BRIEF_PARSE_FAILED", "model did not return valid JSON brief", 502
            ) from exc
        if not isinstance(brief, dict) or not brief.get("title"):
            raise AssistantError("BRIEF_PARSE_FAILED", "brief missing title", 502)

        # Normalise fields defensively.
        brief.setdefault("topic", idea[:300])
        brief.setdefault("audience", audience or "general readers")
        brief.setdefault("tone", tone or "professional")
        brief.setdefault("keywords", [])
        brief.setdefault("outline", [])
        brief.setdefault("imagePrompt", "")
        brief["keywords"] = [str(k)[:80] for k in brief["keywords"]][:10]
        brief["outline"] = [str(o)[:200] for o in brief["outline"]][:12]
        brief["imagePrompt"] = str(brief["imagePrompt"])[:2000]
        brief["title"] = str(brief["title"])[:300]

        return {
            "brief": brief,
            "model": entry.model_name,
            "provider": entry.provider_name,
            "promptTokens": completion.prompt_tokens,
            "completionTokens": completion.completion_tokens,
        }

    @staticmethod
    def brief_to_job_prompt(brief: dict) -> str:
        """Compile a structured brief into the generation prompt for /jobs."""
        outline = "\n".join(f"{i}. {h}" for i, h in enumerate(brief.get("outline") or [], 1))
        keywords = ", ".join(brief.get("keywords") or [])
        return (
            f"Write a complete blog post.\n\n"
            f"Title: {brief.get('title')}\n"
            f"Topic: {brief.get('topic')}\n"
            f"Audience: {brief.get('audience')}\n"
            f"Tone: {brief.get('tone')}\n"
            f"Keywords to cover naturally: {keywords}\n\n"
            f"Outline:\n{outline}\n\n"
            "Requirements: Markdown format, engaging introduction, clear H2/H3 "
            "headings following the outline, practical examples where relevant, "
            "and a conclusion with a takeaway. Approximately 1200-1800 words."
        )
