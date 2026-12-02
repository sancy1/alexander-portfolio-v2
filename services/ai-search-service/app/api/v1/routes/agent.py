"""Agent chat endpoint — SSE streaming, anonymous-friendly."""

from __future__ import annotations

import json
import uuid
from collections.abc import AsyncIterator

from fastapi import APIRouter, Depends, Request
from fastapi.responses import StreamingResponse
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import (
    TENANT,
    check_risk_gate,
    db_session,
    get_visitor,
)
from app.application.agent import chat_events
from app.application.model_router import ModelRouter
from app.core.ratelimit import RateLimiter
from app.core.session import Visitor

router = APIRouter(prefix="/api/v1/agent", tags=["agent"])

# Per-subject chat limit — complements the per-IP middleware so cookie/IP
# rotation cannot fully bypass abuse controls on the most expensive endpoint.
_subject_limiter = RateLimiter()
SUBJECT_CHAT_LIMIT_PER_MIN = 30


class ChatRequest(BaseModel):
    message: str = Field(min_length=1, max_length=2000)
    conversation_id: uuid.UUID | None = None
    page_url: str | None = Field(default=None, max_length=2000)  # feature 2.10


def _sse(event: str, data: dict) -> str:
    return f"event: {event}\ndata: {json.dumps(data)}\n\n"


@router.post("/chat")
async def chat(
    body: ChatRequest,
    request: Request,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
):
    """Streaming chat. Visitors need no account; a signed anon cookie is issued."""
    await check_risk_gate(request, visitor, "agent.chat")
    if not _subject_limiter.allow(f"chat:{visitor.subject}", SUBJECT_CHAT_LIMIT_PER_MIN):
        from fastapi import HTTPException

        raise HTTPException(status_code=429, detail="rate_limited")

    router_ml = ModelRouter(session)
    session_id = visitor.subject

    async def events() -> AsyncIterator[str]:
        try:
            async for event, payload in chat_events(
                session,
                router_ml,
                visitor,
                message=body.message,
                conversation_id=body.conversation_id,
                tenant=TENANT,
                session_id=session_id,
                page_url=body.page_url,
            ):
                yield _sse(event, payload)
        except PermissionError:
            yield _sse("error", {"message": "Conversation not found."})
            yield _sse("done", {})
        except Exception:  # noqa: BLE001 — SSE boundary must not leak internals
            yield _sse("error", {"message": "Something went wrong."})
            yield _sse("done", {})

    response = StreamingResponse(events(), media_type="text/event-stream")
    response.headers["Cache-Control"] = "no-cache"
    response.headers["X-Accel-Buffering"] = "no"

    # Issue/refresh the anonymous session cookie when needed.
    new_token = getattr(request.state, "new_session_token", None)
    if new_token:
        from app.core.config import get_settings

        settings = get_settings()
        host = (request.url.hostname or "").lower()
        local = host in {"localhost", "127.0.0.1", "::1"}
        response.set_cookie(
            settings.session_cookie_name,
            new_token,
            max_age=settings.session_ttl_days * 86400,
            httponly=True,
            samesite="lax",
            secure=not local,
        )
    return response


@router.get("/conversations")
async def list_conversations(
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    rows = (
        await session.execute(
            text(
                "SELECT id, title, created_at, updated_at FROM ai_search.conversations "
                "WHERE tenant_id = :t AND subject = :s ORDER BY updated_at DESC LIMIT 50"
            ),
            {"t": TENANT, "s": visitor.subject},
        )
    ).all()
    return {
        "conversations": [
            {
                "id": str(r[0]),
                "title": r[1],
                "created_at": r[2].isoformat(),
                "updated_at": r[3].isoformat(),
            }
            for r in rows
        ]
    }


class RenameRequest(BaseModel):
    title: str = Field(min_length=1, max_length=200)


@router.patch("/conversations/{conversation_id}")
async def rename_conversation(
    conversation_id: uuid.UUID,
    body: RenameRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Rename a conversation (ChatGPT-style title edit)."""
    result = await session.execute(
        text(
            "UPDATE ai_search.conversations SET title = :title, updated_at = now() "
            "WHERE id = :id AND tenant_id = :t AND subject = :s"
        ),
        {"id": conversation_id, "t": TENANT, "s": visitor.subject, "title": body.title.strip()},
    )
    await session.commit()
    if result.rowcount == 0:
        from fastapi import HTTPException

        raise HTTPException(status_code=404, detail="not_found")
    return {"id": str(conversation_id), "title": body.title.strip()}


@router.get("/conversations/{conversation_id}")
async def get_conversation(
    conversation_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    conv = (
        await session.execute(
            text(
                "SELECT id, title FROM ai_search.conversations "
                "WHERE id = :id AND tenant_id = :t AND subject = :s"
            ),
            {"id": conversation_id, "t": TENANT, "s": visitor.subject},
        )
    ).first()
    if not conv:
        return {"error": "not_found"}
    rows = (
        await session.execute(
            text(
                "SELECT role, content, sources, created_at FROM ai_search.messages "
                "WHERE conversation_id = :c ORDER BY id"
            ),
            {"c": conversation_id},
        )
    ).all()
    return {
        "conversation_id": str(conversation_id),
        "title": conv[1],
        "messages": [
            {"role": r[0], "content": r[1], "sources": r[2], "created_at": r[3].isoformat()}
            for r in rows
        ],
    }


@router.delete("/conversations/{conversation_id}", status_code=204)
async def delete_conversation(
    conversation_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> None:
    result = await session.execute(
        text(
            "DELETE FROM ai_search.conversations WHERE id = :id AND tenant_id = :t AND subject = :s"
        ),
        {"id": conversation_id, "t": TENANT, "s": visitor.subject},
    )
    await session.commit()
    if result.rowcount == 0:
        from fastapi import HTTPException

        raise HTTPException(status_code=404, detail="not_found")


@router.post("/reset")
async def reset_conversation(
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Start fresh: archive current context by clearing the rolling summary.

    The widget calls this when the user picks 'New chat'; history rows are kept
    for the record but the summary no longer carries over.
    """
    result = await session.execute(
        text(
            "UPDATE ai_search.conversations SET summary = NULL, updated_at = now() "
            "WHERE tenant_id = :t AND subject = :s"
        ),
        {"t": TENANT, "s": visitor.subject},
    )
    await session.commit()
    return {"reset": True, "conversations_touched": result.rowcount or 0}


class ClickRequest(BaseModel):
    query: str = Field(min_length=1, max_length=500)
    document_id: int
    rank: int
    url: str = Field(min_length=1, max_length=2000)


@router.post("/click", status_code=201)
async def record_click(
    body: ClickRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Record a click on a search result for learning."""
    from app.application import learning

    await learning.record_click_pattern(
        session,
        tenant=TENANT,
        subject=visitor.subject,
        query=body.query,
        document_id=body.document_id,
        rank=body.rank,
        clicked=True,
    )

    # Update user profile with click
    await learning.update_profile_from_search(
        session, TENANT, visitor.subject, body.query, [body.url]
    )

    await session.commit()
    return {"recorded": True}


class FeedbackRequest(BaseModel):
    rating: int = Field(ge=1, le=5)
    reason: str | None = Field(default=None, max_length=500)
    conversation_id: uuid.UUID | None = None
    message_id: int | None = None


@router.post("/feedback", status_code=201)
async def submit_feedback(
    body: FeedbackRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Thumbs up/down + optional reason on an answer (feature 9.5/11.x)."""
    await session.execute(
        text(
            "INSERT INTO ai_search.feedback "
            "(tenant_id, conversation_id, message_id, subject, rating, reason) "
            "VALUES (:t, :c, :m, :s, :r, :reason)"
        ),
        {
            "t": TENANT,
            "c": body.conversation_id,
            "m": body.message_id,
            "s": visitor.subject,
            "r": body.rating,
            "reason": body.reason,
        },
    )

    # Record feedback signal for learning
    from app.application import learning

    signal_type = (
        "thumbs_up" if body.rating >= 4 else "thumbs_down" if body.rating <= 2 else "neutral"
    )
    await learning.record_feedback_signal(
        session,
        tenant=TENANT,
        signal_type=signal_type,
        subject=visitor.subject,
        conversation_id=str(body.conversation_id) if body.conversation_id else None,
        message_id=body.message_id,
        weight=1.0 if body.rating >= 4 else -1.0 if body.rating <= 2 else 0.0,
    )

    # Update user profile with feedback
    await learning.update_profile_from_feedback(session, TENANT, visitor.subject, body.rating, "")

    await session.commit()
    return {"recorded": True}


@router.post("/conversations/{conversation_id}/share")
async def share_conversation(
    conversation_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Create a shareable read-only link for a conversation (feature 5.7)."""
    import secrets

    token = secrets.token_urlsafe(24)
    result = await session.execute(
        text(
            "UPDATE ai_search.conversations SET shared_token = :tok "
            "WHERE id = :id AND tenant_id = :t AND subject = :s"
        ),
        {"tok": token, "id": conversation_id, "t": TENANT, "s": visitor.subject},
    )
    await session.commit()
    if result.rowcount == 0:
        from fastapi import HTTPException

        raise HTTPException(status_code=404, detail="not_found")
    return {"share_token": token}


@router.get("/shared/{token}")
async def get_shared_conversation(
    token: str,
    session: AsyncSession = Depends(db_session),
) -> dict:
    """Read a shared conversation — public, read-only (feature 5.7)."""
    conv = (
        await session.execute(
            text(
                "SELECT id, title FROM ai_search.conversations "
                "WHERE shared_token = :tok AND tenant_id = :t"
            ),
            {"tok": token, "t": TENANT},
        )
    ).first()
    if not conv:
        return {"error": "not_found"}
    rows = (
        await session.execute(
            text(
                "SELECT role, content, sources, created_at FROM ai_search.messages "
                "WHERE conversation_id = :c ORDER BY id"
            ),
            {"c": conv[0]},
        )
    ).all()
    return {
        "title": conv[1],
        "messages": [
            {"role": r[0], "content": r[1], "sources": r[2], "created_at": r[3].isoformat()}
            for r in rows
        ],
    }


class HandoffRequest(BaseModel):
    conversation_id: uuid.UUID | None = None
    reason: str | None = Field(default=None, max_length=500)


@router.post("/handoff", status_code=201)
async def request_handoff(
    body: HandoffRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Escalate to a human agent (feature 9.6)."""
    summary = ""
    if body.conversation_id:
        msgs = (
            await session.execute(
                text(
                    "SELECT role, content FROM ai_search.messages "
                    "WHERE conversation_id = :c ORDER BY id DESC LIMIT 6"
                ),
                {"c": body.conversation_id},
            )
        ).all()
        summary = "\n".join(f"{r[0]}: {r[1][:300]}" for r in reversed(msgs))[:2000]
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.handoffs (tenant_id, subject, conversation_id, summary) "
                "VALUES (:t, :s, :c, :sum) RETURNING id"
            ),
            {
                "t": TENANT,
                "s": visitor.subject,
                "c": body.conversation_id,
                "sum": (summary or body.reason or "Visitor requested human help")[:4000],
            },
        )
    ).first()
    await session.commit()
    return {"handoff_id": str(row[0]), "status": "open"}


@router.get("/handoffs")
async def list_handoffs(
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    rows = (
        await session.execute(
            text(
                "SELECT id, status, summary, created_at FROM ai_search.handoffs "
                "WHERE tenant_id = :t AND subject = :s ORDER BY created_at DESC LIMIT 20"
            ),
            {"t": TENANT, "s": visitor.subject},
        )
    ).all()
    return {
        "handoffs": [
            {"id": str(r[0]), "status": r[1], "summary": r[2], "created_at": r[3].isoformat()}
            for r in rows
        ]
    }


@router.get("/preferences")
async def get_preferences(
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    """Long-term visitor preferences (feature 5.6)."""
    row = (
        await session.execute(
            text(
                "SELECT prefs FROM ai_search.user_preferences WHERE tenant_id = :t AND subject = :s"
            ),
            {"t": TENANT, "s": visitor.subject},
        )
    ).first()
    prefs = row[0] if row else {}
    if isinstance(prefs, str):
        import json as _json

        prefs = _json.loads(prefs)
    return {"preferences": prefs or {}}


class PreferencesRequest(BaseModel):
    preferences: dict = Field(default_factory=dict)


@router.put("/preferences")
async def put_preferences(
    body: PreferencesRequest,
    session: AsyncSession = Depends(db_session),
    visitor: Visitor = Depends(get_visitor),
) -> dict:
    import json as _json

    if len(_json.dumps(body.preferences, default=str)) > 10_000:
        from fastapi import HTTPException

        raise HTTPException(status_code=422, detail="preferences too large")
    await session.execute(
        text(
            "INSERT INTO ai_search.user_preferences (tenant_id, subject, prefs) "
            "VALUES (:t, :s, CAST(:p AS jsonb)) "
            "ON CONFLICT (tenant_id, subject) DO UPDATE SET "
            "prefs = EXCLUDED.prefs, updated_at = now()"
        ),
        {"t": TENANT, "s": visitor.subject, "p": _json.dumps(body.preferences)},
    )
    await session.commit()
    return {"saved": True}
