"""Usage metering and cost budgets (features 10.7, 11.x).

Estimates token cost from provider/model pricing env config and enforces an
optional daily budget per tenant. Budget checks are best-effort: when the
budget is exhausted the agent falls back to search-only answers.
"""

from __future__ import annotations

from typing import Any

import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.core.config import get_settings

logger = structlog.get_logger("usage")

# USD per 1M tokens: (prompt, completion). Env-overridable per model substring.
_DEFAULT_PRICING = {
    "gpt-4o-mini": (0.15, 0.60),
    "gpt-4o": (2.50, 10.00),
    "llama": (0.20, 0.60),
    "fake": (0.0, 0.0),
}


def estimate_cost(model_name: str, prompt_tokens: int, completion_tokens: int) -> float:
    name = model_name.lower()
    for key, (pin, pout) in _DEFAULT_PRICING.items():
        if key in name:
            return (prompt_tokens * pin + completion_tokens * pout) / 1_000_000
    # Conservative default for unknown models.
    return (prompt_tokens * 1.0 + completion_tokens * 3.0) / 1_000_000


async def record_usage(
    session: AsyncSession,
    *,
    tenant: str,
    subject: str | None,
    kind: str,
    model_name: str | None = None,
    provider_name: str | None = None,
    prompt_tokens: int = 0,
    completion_tokens: int = 0,
) -> None:
    cost = estimate_cost(model_name or "", prompt_tokens, completion_tokens)
    try:
        await session.execute(
            text(
                "INSERT INTO ai_search.usage_events "
                "(tenant_id, subject, kind, model_name, provider_name, "
                " prompt_tokens, completion_tokens, estimated_cost_usd) "
                "VALUES (:t, :s, :k, :m, :p, :pt, :ct, :c)"
            ),
            {
                "t": tenant,
                "s": subject,
                "k": kind,
                "m": model_name,
                "p": provider_name,
                "pt": prompt_tokens,
                "ct": completion_tokens,
                "c": cost,
            },
        )
        await session.commit()
    except Exception:  # noqa: BLE001 — metering must never break a request
        logger.warning("usage recording failed")


async def daily_cost_usd(session: AsyncSession, tenant: str) -> float:
    row = (
        await session.execute(
            text(
                "SELECT COALESCE(sum(estimated_cost_usd), 0) FROM ai_search.usage_events "
                "WHERE tenant_id = :t AND created_at > now() - interval '24 hours'"
            ),
            {"t": tenant},
        )
    ).scalar_one()
    return float(row)


async def budget_exceeded(session: AsyncSession, tenant: str) -> bool:
    """True when today's estimated spend exceeds the daily budget (0=off)."""
    budget = get_settings().daily_cost_budget_usd
    if budget <= 0:
        return False
    return await daily_cost_usd(session, tenant) >= budget


async def usage_summary(session: AsyncSession, tenant: str, days: int = 30) -> dict[str, Any]:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT kind, count(*) AS calls, sum(prompt_tokens) AS pt, "
                    "sum(completion_tokens) AS ct, sum(estimated_cost_usd) AS cost "
                    "FROM ai_search.usage_events "
                    "WHERE tenant_id = :t AND created_at > now() - make_interval(days => :d) "
                    "GROUP BY kind ORDER BY cost DESC"
                ),
                {"t": tenant, "d": days},
            )
        )
        .mappings()
        .all()
    )
    return {
        "days": days,
        "by_kind": [
            {
                "kind": r["kind"],
                "calls": r["calls"],
                "prompt_tokens": r["pt"] or 0,
                "completion_tokens": r["ct"] or 0,
                "estimated_cost_usd": float(r["cost"] or 0),
            }
            for r in rows
        ],
        "daily_cost_usd": await daily_cost_usd(session, tenant),
    }
