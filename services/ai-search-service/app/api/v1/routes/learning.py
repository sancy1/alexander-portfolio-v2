"""Learning & intelligence endpoints: related topics, suggested questions,
user profiles, A/B tests, capability stats."""

from __future__ import annotations

import uuid
from typing import Any

from fastapi import APIRouter, Depends, Query
from pydantic import BaseModel, Field
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session, get_visitor
from app.application import learning
from app.core.session import Visitor

router = APIRouter(prefix="/api/v1/learning", tags=["learning"])


# ---- Related Topics ----

@router.get("/related-topics")
async def get_related_topics(
    query: str = Query(..., min_length=1, max_length=500),
    limit: int = Query(default=5, ge=1, le=20),
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Get related topics for a query."""
    topics = await learning.get_related_topics(session, TENANT, query, limit)
    return {"topics": topics}


class RelatedTopicRequest(BaseModel):
    query: str = Field(min_length=1, max_length=500)
    related_query: str = Field(min_length=1, max_length=500)
    similarity_score: float = Field(default=0.0, ge=0.0, le=1.0)


@router.post("/related-topics", status_code=201)
async def record_related_topic(
    body: RelatedTopicRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Record a related topic (admin/internal use)."""
    await learning.record_related_topic(
        session, TENANT, body.query, body.related_query, body.similarity_score
    )
    return {"recorded": True}


# ---- Suggested Questions ----

@router.get("/suggested-questions")
async def get_suggested_questions(
    limit: int = Query(default=5, ge=1, le=20),
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Get suggested questions for new visitors."""
    questions = await learning.get_suggested_questions(session, TENANT, limit)
    return {"questions": questions}


@router.get("/suggested-questions/generate")
async def generate_suggested_questions(
    limit: int = Query(default=5, ge=1, le=20),
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Generate suggested questions from content."""
    questions = await learning.generate_suggested_questions_from_content(
        session, TENANT, limit
    )
    return {"questions": questions}


class SuggestedQuestionClickRequest(BaseModel):
    question: str = Field(min_length=1, max_length=500)


@router.post("/suggested-questions/click", status_code=201)
async def record_suggested_question_click(
    body: SuggestedQuestionClickRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Record a click on a suggested question."""
    await learning.record_suggested_question_click(session, TENANT, body.question)
    return {"recorded": True}


# ---- User Profile ----

@router.get("/profile")
async def get_user_profile(
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Get user profile and preferences."""
    prefs = await learning.get_user_preferences(session, TENANT, visitor.subject)
    return {"profile": prefs}


# ---- A/B Testing ----

class ABTestCreateRequest(BaseModel):
    name: str = Field(min_length=1, max_length=200)
    description: str | None = Field(default=None, max_length=1000)
    variant_a: dict[str, Any] = Field(default_factory=dict)
    variant_b: dict[str, Any] = Field(default_factory=dict)
    traffic_split: float = Field(default=0.5, ge=0.0, le=1.0)
    metric: str = Field(default="ctr", max_length=50)


@router.post("/ab-tests", status_code=201)
async def create_ab_test(
    body: ABTestCreateRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Create a new A/B test (admin use)."""
    test_id = await learning.create_ab_test(
        session,
        TENANT,
        body.name,
        body.description,
        body.variant_a,
        body.variant_b,
        body.traffic_split,
        body.metric,
    )
    return {"test_id": test_id}


@router.get("/ab-tests/{test_id}")
async def get_ab_test_results(
    test_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Get A/B test results."""
    results = await learning.get_ab_test_results(session, str(test_id))
    return results


# ---- Capability Stats ----

@router.get("/capability-stats")
async def get_capability_stats(
    limit: int = Query(default=20, ge=1, le=100),
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Get capability usage statistics."""
    stats = await learning.get_capability_stats(session, TENANT, limit)
    return {"stats": stats}


# ---- Auto-Synonyms ----

@router.get("/auto-synonyms")
async def discover_synonyms(
    min_cooccurrence: int = Query(default=5, ge=1, le=100),
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Discover potential synonyms from term co-occurrence."""
    synonyms = await learning.discover_synonyms(session, TENANT, min_cooccurrence)
    return {"synonyms": synonyms}
