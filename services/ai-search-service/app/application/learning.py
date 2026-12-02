"""Learning & intelligence module: feedback loops, personalization,
auto-synonyms, A/B testing, capability usage tracking.

This module implements the self-improving capabilities of the AI search agent.
"""

from __future__ import annotations

import json
import random
from datetime import UTC, datetime
from typing import Any

from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession


# ---- User Profile Management ----


async def get_or_create_profile(session: AsyncSession, tenant: str, subject: str) -> dict[str, Any]:
    """Get or create a user profile for personalization."""
    row = (
        (
            await session.execute(
                text("SELECT * FROM ai_search.user_profiles WHERE tenant_id = :t AND subject = :s"),
                {"t": tenant, "s": subject},
            )
        )
        .mappings()
        .first()
    )

    if row:
        return dict(row)

    # Create new profile
    await session.execute(
        text(
            "INSERT INTO ai_search.user_profiles (tenant_id, subject) "
            "VALUES (:t, :s) ON CONFLICT (tenant_id, subject) DO NOTHING"
        ),
        {"t": tenant, "s": subject},
    )
    await session.commit()

    row = (
        (
            await session.execute(
                text("SELECT * FROM ai_search.user_profiles WHERE tenant_id = :t AND subject = :s"),
                {"t": tenant, "s": subject},
            )
        )
        .mappings()
        .first()
    )
    return dict(row) if row else {}


async def update_profile_from_search(
    session: AsyncSession,
    tenant: str,
    subject: str,
    query: str,
    clicked_urls: list[str] | None = None,
) -> None:
    """Update user profile based on search behavior."""
    profile = await get_or_create_profile(session, tenant, subject)

    # Update search history (keep last 100)
    history = profile.get("search_history", [])
    if isinstance(history, str):
        history = json.loads(history)
    history.append({"query": query, "timestamp": datetime.now(UTC).isoformat()})
    history = history[-100:]

    # Update interests based on query terms
    interests = profile.get("interests", {})
    if isinstance(interests, str):
        interests = json.loads(interests)
    for term in query.lower().split():
        if len(term) > 3:
            interests[term] = interests.get(term, 0) + 1

    # Update clicked documents
    clicked = profile.get("clicked_documents", [])
    if isinstance(clicked, str):
        clicked = json.loads(clicked)
    if clicked_urls:
        clicked.extend(clicked_urls)
        clicked = clicked[-50:]

    await session.execute(
        text(
            "UPDATE ai_search.user_profiles SET "
            "search_history = CAST(:h AS jsonb), "
            "interests = CAST(:i AS jsonb), "
            "clicked_documents = CAST(:c AS jsonb), "
            "total_searches = total_searches + 1, "
            "last_active = now(), "
            "updated_at = now() "
            "WHERE tenant_id = :t AND subject = :s"
        ),
        {
            "t": tenant,
            "s": subject,
            "h": json.dumps(history),
            "i": json.dumps(interests),
            "c": json.dumps(clicked),
        },
    )
    await session.commit()


async def update_profile_from_feedback(
    session: AsyncSession,
    tenant: str,
    subject: str,
    rating: int,
    query: str,
) -> None:
    """Update user profile based on feedback."""
    profile = await get_or_create_profile(session, tenant, subject)

    feedback_history = profile.get("feedback_history", [])
    if isinstance(feedback_history, str):
        feedback_history = json.loads(feedback_history)
    feedback_history.append(
        {
            "query": query,
            "rating": rating,
            "timestamp": datetime.now(UTC).isoformat(),
        }
    )
    feedback_history = feedback_history[-50:]

    # Calculate average rating
    ratings = [f["rating"] for f in feedback_history if "rating" in f]
    avg_rating = sum(ratings) / len(ratings) if ratings else None

    await session.execute(
        text(
            "UPDATE ai_search.user_profiles SET "
            "feedback_history = CAST(:f AS jsonb), "
            "avg_rating = :r, "
            "updated_at = now() "
            "WHERE tenant_id = :t AND subject = :s"
        ),
        {
            "t": tenant,
            "s": subject,
            "f": json.dumps(feedback_history),
            "r": avg_rating,
        },
    )
    await session.commit()


async def get_user_preferences(session: AsyncSession, tenant: str, subject: str) -> dict[str, Any]:
    """Get personalized preferences for a user."""
    profile = await get_or_create_profile(session, tenant, subject)

    interests = profile.get("interests", {})
    if isinstance(interests, str):
        interests = json.loads(interests)

    # Get top interests
    top_interests = sorted(interests.items(), key=lambda x: x[1], reverse=True)[:10]

    return {
        "top_interests": [term for term, _ in top_interests],
        "total_searches": profile.get("total_searches", 0),
        "total_clicks": profile.get("total_clicks", 0),
        "avg_rating": profile.get("avg_rating"),
        "preferred_topics": profile.get("preferred_topics", []),
        "preferred_content_types": profile.get("preferred_content_types", []),
    }


# ---- Feedback Signals ----


async def record_feedback_signal(
    session: AsyncSession,
    tenant: str,
    signal_type: str,
    subject: str | None = None,
    conversation_id: str | None = None,
    message_id: int | None = None,
    document_id: int | None = None,
    query: str | None = None,
    weight: float = 1.0,
) -> None:
    """Record a feedback signal for learning."""
    await session.execute(
        text(
            "INSERT INTO ai_search.feedback_signals "
            "(tenant_id, subject, conversation_id, message_id, signal_type, "
            " document_id, query, weight) "
            "VALUES (:t, :s, :c, :m, :st, :d, :q, :w)"
        ),
        {
            "t": tenant,
            "s": subject,
            "c": conversation_id,
            "m": message_id,
            "st": signal_type,
            "d": document_id,
            "q": query,
            "w": weight,
        },
    )
    await session.commit()


async def get_document_feedback_score(
    session: AsyncSession, tenant: str, document_id: int
) -> float:
    """Get aggregated feedback score for a document."""
    row = (
        await session.execute(
            text(
                "SELECT COALESCE(SUM(CASE "
                "  WHEN signal_type = 'thumbs_up' THEN weight "
                "  WHEN signal_type = 'thumbs_down' THEN -weight "
                "  WHEN signal_type = 'click' THEN weight * 0.5 "
                "  ELSE 0 END), 0) as score "
                "FROM ai_search.feedback_signals "
                "WHERE tenant_id = :t AND document_id = :d"
            ),
            {"t": tenant, "d": document_id},
        )
    ).scalar_one()
    return float(row or 0)


# ---- Click Patterns ----


async def record_click_pattern(
    session: AsyncSession,
    tenant: str,
    subject: str | None,
    query: str,
    document_id: int,
    rank: int,
    clicked: bool = True,
    time_to_click_ms: int | None = None,
) -> None:
    """Record a click pattern for learning."""
    await session.execute(
        text(
            "INSERT INTO ai_search.click_patterns "
            "(tenant_id, subject, query, document_id, rank, clicked, time_to_click_ms) "
            "VALUES (:t, :s, :q, :d, :r, :c, :ttc)"
        ),
        {
            "t": tenant,
            "s": subject,
            "q": query,
            "d": document_id,
            "r": rank,
            "c": clicked,
            "ttc": time_to_click_ms,
        },
    )
    await session.commit()


async def get_document_click_score(
    session: AsyncSession, tenant: str, document_id: int, query: str
) -> float:
    """Get click-through score for a document in context of a query."""
    row = (
        await session.execute(
            text(
                "SELECT "
                "  COUNT(*) FILTER (WHERE clicked = true) as clicks, "
                "  COUNT(*) as total "
                "FROM ai_search.click_patterns "
                "WHERE tenant_id = :t AND document_id = :d AND query = :q"
            ),
            {"t": tenant, "d": document_id, "q": query},
        )
    ).first()

    if not row or row[1] == 0:
        return 0.0

    clicks, total = row
    return clicks / total


# ---- Query Reformulation Learning ----


async def record_query_reformulation(
    session: AsyncSession,
    tenant: str,
    original_query: str,
    resolved_query: str,
    context_used: str | None = None,
    success: bool = False,
    click_through: bool = False,
    feedback_rating: int | None = None,
) -> None:
    """Record a query reformulation for learning."""
    await session.execute(
        text(
            "INSERT INTO ai_search.query_reformulations "
            "(tenant_id, original_query, resolved_query, context_used, "
            " success, click_through, feedback_rating) "
            "VALUES (:t, :oq, :rq, :cu, :s, :ct, :fr)"
        ),
        {
            "t": tenant,
            "oq": original_query,
            "rq": resolved_query,
            "cu": context_used,
            "s": success,
            "ct": click_through,
            "fr": feedback_rating,
        },
    )
    await session.commit()


async def get_successful_reformulations(
    session: AsyncSession, tenant: str, limit: int = 100
) -> list[dict[str, Any]]:
    """Get successful query reformulations for learning."""
    rows = (
        (
            await session.execute(
                text(
                    "SELECT original_query, resolved_query, context_used, "
                    "       success, click_through, feedback_rating "
                    "FROM ai_search.query_reformulations "
                    "WHERE tenant_id = :t AND success = true "
                    "ORDER BY created_at DESC LIMIT :l"
                ),
                {"t": tenant, "l": limit},
            )
        )
        .mappings()
        .all()
    )
    return [dict(r) for r in rows]


# ---- Auto-Synonym Discovery ----


async def record_term_cooccurrence(
    session: AsyncSession,
    tenant: str,
    term_a: str,
    term_b: str,
) -> None:
    """Record term co-occurrence for auto-synonym discovery."""
    # Normalize terms
    term_a = term_a.lower().strip()
    term_b = term_b.lower().strip()
    if term_a == term_b or len(term_a) < 3 or len(term_b) < 3:
        return

    # Ensure consistent ordering
    if term_a > term_b:
        term_a, term_b = term_b, term_a

    await session.execute(
        text(
            "INSERT INTO ai_search.document_cooccurrence "
            "(tenant_id, term_a, term_b, co_occurrence_count) "
            "VALUES (:t, :a, :b, 1) "
            "ON CONFLICT (tenant_id, term_a, term_b) "
            "DO UPDATE SET co_occurrence_count = co_occurrence_count + 1, "
            "              last_seen = now()"
        ),
        {"t": tenant, "a": term_a, "b": term_b},
    )
    await session.commit()


async def discover_synonyms(
    session: AsyncSession, tenant: str, min_cooccurrence: int = 5
) -> list[dict[str, Any]]:
    """Discover potential synonyms from term co-occurrence."""
    rows = (
        (
            await session.execute(
                text(
                    "SELECT term_a, term_b, co_occurrence_count "
                    "FROM ai_search.document_cooccurrence "
                    "WHERE tenant_id = :t AND co_occurrence_count >= :min "
                    "ORDER BY co_occurrence_count DESC LIMIT 100"
                ),
                {"t": tenant, "min": min_cooccurrence},
            )
        )
        .mappings()
        .all()
    )

    # Group by term_a to find potential synonyms
    synonyms: dict[str, list[str]] = {}
    for row in rows:
        term_a = row["term_a"]
        term_b = row["term_b"]
        if term_a not in synonyms:
            synonyms[term_a] = []
        synonyms[term_a].append(term_b)

    return [{"term": term, "synonyms": syns[:5]} for term, syns in synonyms.items()]


# ---- A/B Testing ----


async def create_ab_test(
    session: AsyncSession,
    tenant: str,
    name: str,
    description: str | None,
    variant_a: dict[str, Any],
    variant_b: dict[str, Any],
    traffic_split: float = 0.5,
    metric: str = "ctr",
) -> str:
    """Create a new A/B test."""
    test_id = (
        await session.execute(
            text(
                "INSERT INTO ai_search.ab_tests "
                "(tenant_id, name, description, variant_a, variant_b, "
                " traffic_split, metric, status) "
                "VALUES (:t, :n, :d, CAST(:va AS jsonb), CAST(:vb AS jsonb), "
                "        :ts, :m, 'draft') RETURNING id"
            ),
            {
                "t": tenant,
                "n": name,
                "d": description,
                "va": json.dumps(variant_a),
                "vb": json.dumps(variant_b),
                "ts": traffic_split,
                "m": metric,
            },
        )
    ).scalar_one()
    await session.commit()
    return str(test_id)


async def assign_user_to_variant(
    session: AsyncSession,
    test_id: str,
    tenant: str,
    subject: str,
) -> str:
    """Assign a user to an A/B test variant."""
    # Check if already assigned
    existing = (
        await session.execute(
            text(
                "SELECT variant FROM ai_search.ab_test_assignments "
                "WHERE test_id = :t AND subject = :s"
            ),
            {"t": test_id, "s": subject},
        )
    ).scalar_one_or_none()

    if existing:
        return existing

    # Get test details
    test = (
        await session.execute(
            text(
                "SELECT traffic_split, status FROM ai_search.ab_tests "
                "WHERE id = :t AND tenant_id = :tenant"
            ),
            {"t": test_id, "tenant": tenant},
        )
    ).first()

    if not test or test[1] != "running":
        return "control"

    # Assign based on traffic split
    split = float(test[0])
    variant = "a" if random.random() < split else "b"

    await session.execute(
        text(
            "INSERT INTO ai_search.ab_test_assignments "
            "(test_id, tenant_id, subject, variant) "
            "VALUES (:t, :tenant, :s, :v) "
            "ON CONFLICT (test_id, subject) DO NOTHING"
        ),
        {"t": test_id, "tenant": tenant, "s": subject, "v": variant},
    )
    await session.commit()
    return variant


async def record_ab_test_event(
    session: AsyncSession,
    test_id: str,
    tenant: str,
    subject: str,
    variant: str,
    event_type: str,
    metric_value: float | None = None,
) -> None:
    """Record an A/B test event."""
    await session.execute(
        text(
            "INSERT INTO ai_search.ab_test_events "
            "(test_id, tenant_id, subject, variant, event_type, metric_value) "
            "VALUES (:t, :tenant, :s, :v, :e, :m)"
        ),
        {
            "t": test_id,
            "tenant": tenant,
            "s": subject,
            "v": variant,
            "e": event_type,
            "m": metric_value,
        },
    )
    await session.commit()


async def get_ab_test_results(session: AsyncSession, test_id: str) -> dict[str, Any]:
    """Get A/B test results."""
    # Get test info
    test = (
        await session.execute(
            text(
                "SELECT name, metric, status, variant_a, variant_b "
                "FROM ai_search.ab_tests WHERE id = :t"
            ),
            {"t": test_id},
        )
    ).first()

    if not test:
        return {}

    # Get event counts by variant
    events = (
        await session.execute(
            text(
                "SELECT variant, event_type, COUNT(*) as count, "
                "       AVG(metric_value) as avg_value "
                "FROM ai_search.ab_test_events "
                "WHERE test_id = :t "
                "GROUP BY variant, event_type"
            ),
            {"t": test_id},
        )
    ).all()

    results = {"a": {}, "b": {}}
    for variant, event_type, count, avg_value in events:
        if variant not in results:
            continue
        results[variant][event_type] = {
            "count": count,
            "avg_value": float(avg_value) if avg_value else None,
        }

    return {
        "name": test[0],
        "metric": test[1],
        "status": test[2],
        "variant_a": test[3],
        "variant_b": test[4],
        "results": results,
    }


# ---- Capability Usage Learning ----


async def record_capability_usage(
    session: AsyncSession,
    tenant: str,
    capability_id: str,
    capability_name: str,
    success: bool,
    latency_ms: int | None = None,
) -> None:
    """Record capability usage for learning."""
    await session.execute(
        text(
            "INSERT INTO ai_search.capability_usage_stats "
            "(tenant_id, capability_id, capability_name, total_invocations, "
            " successful_invocations, failed_invocations, avg_latency_ms, "
            " success_rate, last_used) "
            "VALUES (:t, :c, :cn, 1, :s, :f, :l, :sr, now()) "
            "ON CONFLICT (tenant_id, capability_id) DO UPDATE SET "
            "  total_invocations = total_invocations + 1, "
            "  successful_invocations = successful_invocations + :s, "
            "  failed_invocations = failed_invocations + :f, "
            "  avg_latency_ms = CASE WHEN :l IS NOT NULL THEN "
            "    (avg_latency_ms * total_invocations + :l) / (total_invocations + 1) "
            "    ELSE avg_latency_ms END, "
            "  success_rate = (successful_invocations + :s) / (total_invocations + 1), "
            "  last_used = now(), "
            "  updated_at = now()"
        ),
        {
            "t": tenant,
            "c": capability_id,
            "cn": capability_name,
            "s": 1 if success else 0,
            "f": 0 if success else 1,
            "l": latency_ms,
            "sr": 1.0 if success else 0.0,
        },
    )
    await session.commit()


async def get_capability_stats(
    session: AsyncSession, tenant: str, limit: int = 20
) -> list[dict[str, Any]]:
    """Get capability usage statistics."""
    rows = (
        (
            await session.execute(
                text(
                    "SELECT capability_id, capability_name, total_invocations, "
                    "       successful_invocations, failed_invocations, "
                    "       avg_latency_ms, success_rate, last_used "
                    "FROM ai_search.capability_usage_stats "
                    "WHERE tenant_id = :t "
                    "ORDER BY total_invocations DESC LIMIT :l"
                ),
                {"t": tenant, "l": limit},
            )
        )
        .mappings()
        .all()
    )
    return [dict(r) for r in rows]


# ---- Related Topics ----


async def record_related_topic(
    session: AsyncSession,
    tenant: str,
    query: str,
    related_query: str,
    summary: str | None = None,
    similarity_score: float = 0.0,
) -> None:
    """Record a related topic for a query."""
    await session.execute(
        text(
            "INSERT INTO ai_search.related_topics "
            "(tenant_id, query, related_query, summary, similarity_score, co_occurrence_count) "
            "VALUES (:t, :q, :rq, :s, :ss, 1) "
            "ON CONFLICT (tenant_id, query, related_query) DO UPDATE SET "
            "  co_occurrence_count = co_occurrence_count + 1, "
            "  similarity_score = GREATEST(similarity_score, :ss), "
            "  summary = COALESCE(:s, summary), "
            "  last_seen = now()"
        ),
        {"t": tenant, "q": query, "rq": related_query, "s": summary, "ss": similarity_score},
    )
    await session.commit()


async def get_related_topics(
    session: AsyncSession, tenant: str, query: str, limit: int = 5
) -> list[dict[str, Any]]:
    """Get related topics for a query."""
    rows = (
        (
            await session.execute(
                text(
                    "SELECT related_query, summary, similarity_score, co_occurrence_count "
                    "FROM ai_search.related_topics "
                    "WHERE tenant_id = :t AND query = :q "
                    "ORDER BY similarity_score DESC, co_occurrence_count DESC "
                    "LIMIT :l"
                ),
                {"t": tenant, "q": query, "l": limit},
            )
        )
        .mappings()
        .all()
    )
    return [dict(r) for r in rows]


# ---- Suggested Questions ----


async def get_suggested_questions(
    session: AsyncSession, tenant: str, limit: int = 5
) -> list[dict[str, Any]]:
    """Get suggested questions for new visitors."""
    rows = (
        (
            await session.execute(
                text(
                    "SELECT question, category, priority, click_count "
                    "FROM ai_search.suggested_questions "
                    "WHERE tenant_id = :t AND enabled = true "
                    "ORDER BY priority DESC, click_count DESC "
                    "LIMIT :l"
                ),
                {"t": tenant, "l": limit},
            )
        )
        .mappings()
        .all()
    )
    return [dict(r) for r in rows]


async def record_suggested_question_click(
    session: AsyncSession, tenant: str, question: str
) -> None:
    """Record a click on a suggested question."""
    await session.execute(
        text(
            "UPDATE ai_search.suggested_questions "
            "SET click_count = click_count + 1, last_clicked = now(), "
            "    updated_at = now() "
            "WHERE tenant_id = :t AND question = :q"
        ),
        {"t": tenant, "q": question},
    )
    await session.commit()


async def generate_suggested_questions_from_content(
    session: AsyncSession, tenant: str, limit: int = 5
) -> list[str]:
    """Generate suggested questions from popular content."""
    # Get top documents by recent activity
    rows = (
        (
            await session.execute(
                text(
                    "SELECT title, content_type, source "
                    "FROM ai_search.documents "
                    "WHERE tenant_id = :t AND visibility = 'public' "
                    "ORDER BY updated_at DESC LIMIT :l"
                ),
                {"t": tenant, "l": limit * 2},
            )
        )
        .mappings()
        .all()
    )

    questions = []
    for row in rows:
        title = row["title"]
        content_type = row["content_type"]

        # Generate question based on content type
        if content_type == "article":
            questions.append(f"What is {title}?")
            questions.append(f"How does {title} work?")
        elif content_type == "video":
            questions.append(f"Show me videos about {title}")
        elif content_type == "documentation":
            questions.append(f"How do I use {title}?")
        else:
            questions.append(f"Tell me about {title}")

    return questions[:limit]


# ---- Ranking Adjustment ----


async def get_ranking_adjustment(
    session: AsyncSession,
    tenant: str,
    document_id: int,
    query: str,
) -> float:
    """Get ranking adjustment based on feedback and clicks."""
    adjustment = 0.0

    # Feedback score
    feedback_score = await get_document_feedback_score(session, tenant, document_id)
    adjustment += feedback_score * 0.1  # Weight feedback

    # Click-through score
    click_score = await get_document_click_score(session, tenant, document_id, query)
    adjustment += click_score * 0.2  # Weight clicks

    # Cap adjustment to reasonable range
    return max(-0.5, min(0.5, adjustment))


# ---- Media Enrichment ----


async def get_media_for_documents(
    session: AsyncSession,
    tenant: str,
    document_ids: list[int],
) -> dict[int, dict[str, Any]]:
    """Get media (images, videos) associated with documents."""
    if not document_ids:
        return {}

    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, metadata->>'image_url' as image_url, "
                    "       metadata->>'video_url' as video_url, "
                    "       metadata->>'thumbnail_url' as thumbnail_url "
                    "FROM ai_search.documents "
                    "WHERE tenant_id = :t AND id = ANY(:ids)"
                ),
                {"t": tenant, "ids": document_ids},
            )
        )
        .mappings()
        .all()
    )

    result = {}
    for row in rows:
        doc_id = row["id"]
        result[doc_id] = {
            "image_url": row["image_url"],
            "video_url": row["video_url"],
            "thumbnail_url": row["thumbnail_url"],
        }
    return result
