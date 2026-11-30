"""Search analytics — CTR, zero-result, no-click, satisfaction, alerts."""

from __future__ import annotations

from typing import Any

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession


async def search_metrics(session: AsyncSession, *, tenant: str, days: int = 30) -> dict[str, Any]:
    """Aggregate search quality metrics over the window (feature 8.x)."""
    # Searches + zero-result rate come from search_queries (has result_count).
    qrow = (
        await session.execute(
            text(
                "SELECT count(*), count(*) FILTER (WHERE result_count = 0) "
                "FROM ai_search.search_queries "
                "WHERE tenant_id = :t AND created_at >= now() - make_interval(days => :d)"
            ),
            {"t": tenant, "d": days},
        )
    ).first()
    total, zero = qrow or (0, 0)
    # CTR from per-result impressions.
    row = (
        await session.execute(
            text(
                "SELECT count(*) FILTER (WHERE clicked) AS clicks, "
                "count(*) FILTER (WHERE NOT clicked) AS no_clicks "
                "FROM ai_search.search_results "
                "WHERE tenant_id = :t AND created_at >= now() - make_interval(days => :d)"
            ),
            {"t": tenant, "d": days},
        )
    ).first()
    clicks, no_clicks = row or (0, 0)
    ctr = round(clicks / (clicks + no_clicks), 4) if (clicks + no_clicks) else 0.0

    # Satisfaction from feedback joined to search sessions is approximated by
    # thumbs ratings in the window.
    fb = (
        await session.execute(
            text(
                "SELECT avg(rating), count(*) FROM ai_search.feedback "
                "WHERE tenant_id = :t AND created_at >= now() - make_interval(days => :d)"
            ),
            {"t": tenant, "d": days},
        )
    ).first()
    satisfaction = round(float(fb[0]), 3) if fb and fb[0] else None

    # Top zero-result queries (feature 8.4).
    zero_rows = (
        await session.execute(
            text(
                "SELECT query, count(*) AS n FROM ai_search.search_queries "
                "WHERE tenant_id = :t AND result_count = 0 "
                "AND created_at >= now() - make_interval(days => :d) "
                "GROUP BY query ORDER BY n DESC LIMIT 20"
            ),
            {"t": tenant, "d": days},
        )
    ).all()

    # Failure reasons from tool executions (feature 8.6).
    fails = (
        await session.execute(
            text(
                "SELECT status, count(*) FROM ai_search.tool_executions "
                "WHERE tenant_id = :t AND created_at >= now() - make_interval(days => :d) "
                "GROUP BY status"
            ),
            {"t": tenant, "d": days},
        )
    ).all()

    return {
        "window_days": days,
        "searches": total,
        "clicks": clicks,
        "no_clicks": no_clicks,
        "ctr": ctr,
        "zero_result_rate": round(zero / total, 4) if total else 0.0,
        "satisfaction": satisfaction,
        "top_zero_result_queries": [{"query": r[0], "count": r[1]} for r in zero_rows],
        "agent_run_status": {r[0]: r[1] for r in fails},
        "tool_executions": {r[0]: r[1] for r in fails},
    }


async def check_alert_rules(session: AsyncSession, *, tenant: str) -> list[dict[str, Any]]:
    """Evaluate enabled alert rules against current metrics (feature 8.7)."""
    rules = (
        await session.execute(
            text(
                "SELECT id, metric, comparator, threshold, window_days "
                "FROM ai_search.alert_rules WHERE tenant_id = :t AND enabled"
            ),
            {"t": tenant},
        )
    ).all()
    if not rules:
        return []
    metrics = await search_metrics(session, tenant=tenant, days=30)
    values = {
        "ctr": metrics["ctr"],
        "zero_result_rate": metrics["zero_result_rate"],
        "satisfaction": metrics["satisfaction"] or 0.0,
        "searches": metrics["searches"],
    }
    fired = []
    for rule_id, metric, comp, threshold, _days in rules:
        value = values.get(metric)
        if value is None:
            continue
        hit = (
            (comp == "lt" and value < float(threshold))
            or (comp == "gt" and value > float(threshold))
            or (comp == "eq" and value == float(threshold))
        )
        if hit:
            fired.append(
                {
                    "rule_id": str(rule_id),
                    "metric": metric,
                    "value": value,
                    "threshold": float(threshold),
                }
            )
            await session.execute(
                text(
                    "INSERT INTO ai_search.alert_events (tenant_id, rule_id, metric, value, threshold) "
                    "VALUES (:t, :r, :m, :v, :th)"
                ),
                {"t": tenant, "r": rule_id, "m": metric, "v": value, "th": float(threshold)},
            )
    await session.commit()
    return fired


async def export_feedback(
    session: AsyncSession, *, tenant: str, limit: int = 1000
) -> list[dict[str, Any]]:
    """Feedback export for offline analysis (feature 8.5)."""
    rows = (
        await session.execute(
            text(
                "SELECT id, conversation_id, message_id, rating, reason, created_at "
                "FROM ai_search.feedback WHERE tenant_id = :t "
                "ORDER BY created_at DESC LIMIT :l"
            ),
            {"t": tenant, "l": limit},
        )
    ).all()
    return [
        {
            "id": str(r[0]),
            "conversation_id": str(r[1]) if r[1] else None,
            "message_id": r[2],
            "rating": r[3],
            "reason": r[4],
            "created_at": r[5].isoformat(),
        }
        for r in rows
    ]
