"""Admin API — providers, models, credentials, sources, stats.

All endpoints require an admin JWT (auth-service). Credentials are write-only:
the API returns masked hints, never key material.
"""

from __future__ import annotations

import uuid

from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import db_session, require_admin
from app.core import crypto

router = APIRouter(prefix="/api/v1/search/admin", tags=["admin"])


# ---------- providers ----------


class ProviderIn(BaseModel):
    name: str = Field(min_length=1, max_length=100)
    adapter: str = "openai-compatible"  # openai-compatible | fake
    base_url: str | None = Field(default=None, max_length=500)
    enabled: bool = True


class ProviderPatch(BaseModel):
    adapter: str | None = None
    base_url: str | None = None
    enabled: bool | None = None


@router.get("/providers")
async def list_providers(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT p.id, p.name, p.adapter, p.base_url, p.enabled, "
                    "(SELECT count(*) FROM ai_search.ai_models m WHERE m.provider_id = p.id) AS models, "
                    "(SELECT count(*) FROM ai_search.provider_credentials c WHERE c.provider_id = p.id AND c.status='active') AS credentials "
                    "FROM ai_search.ai_providers p ORDER BY p.name"
                )
            )
        )
        .mappings()
        .all()
    )
    return {"providers": [dict(r) for r in rows]}


@router.post("/providers", status_code=201)
async def create_provider(
    body: ProviderIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    if body.adapter not in ("openai-compatible", "fake"):
        raise HTTPException(status_code=422, detail="adapter must be openai-compatible or fake")
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.ai_providers (name, adapter, base_url, enabled) "
                "VALUES (:n, :a, :b, :e) RETURNING id"
            ),
            {"n": body.name, "a": body.adapter, "b": body.base_url, "e": body.enabled},
        )
    ).first()
    await session.commit()
    return {"id": str(row[0]), "name": body.name}


@router.patch("/providers/{provider_id}")
async def patch_provider(
    provider_id: uuid.UUID,
    body: ProviderPatch,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    sets, params = [], {"id": provider_id}
    for field_name in ("adapter", "base_url", "enabled"):
        value = getattr(body, field_name)
        if value is not None:
            sets.append(f"{field_name} = :{field_name}")
            params[field_name] = value
    if not sets:
        return {"updated": False}
    await session.execute(
        text(f"UPDATE ai_search.ai_providers SET {', '.join(sets)}, updated_at=now() WHERE id=:id"),
        params,
    )
    await session.commit()
    return {"updated": True}


@router.delete("/providers/{provider_id}", status_code=204)
async def delete_provider(
    provider_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.ai_providers WHERE id = :id"), {"id": provider_id}
    )
    await session.commit()


# ---------- models ----------


class ModelIn(BaseModel):
    provider_id: uuid.UUID
    model_name: str = Field(min_length=1, max_length=200)
    role: str = "chat"  # chat | embedding
    context_window: int = 8192
    max_output_tokens: int = 4096
    priority: int = 0
    enabled: bool = True


class ModelPatch(BaseModel):
    role: str | None = None
    priority: int | None = None
    context_window: int | None = None
    max_output_tokens: int | None = None
    enabled: bool | None = None


@router.get("/models")
async def list_models(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT m.id, m.model_name, m.role, m.context_window, m.max_output_tokens, "
                    "m.priority, m.enabled, p.name AS provider, p.adapter, p.base_url "
                    "FROM ai_search.ai_models m JOIN ai_search.ai_providers p ON p.id = m.provider_id "
                    "ORDER BY m.role, m.priority, p.name"
                )
            )
        )
        .mappings()
        .all()
    )
    return {"models": [dict(r) for r in rows]}


@router.post("/models", status_code=201)
async def create_model(
    body: ModelIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    if body.role not in ("chat", "embedding"):
        raise HTTPException(status_code=422, detail="role must be chat or embedding")
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.ai_models "
                "(provider_id, model_name, role, context_window, max_output_tokens, priority, enabled) "
                "VALUES (:p, :m, :r, :cw, :mo, :pr, :e) RETURNING id"
            ),
            {
                "p": body.provider_id,
                "m": body.model_name,
                "r": body.role,
                "cw": body.context_window,
                "mo": body.max_output_tokens,
                "pr": body.priority,
                "e": body.enabled,
            },
        )
    ).first()
    await session.commit()
    return {"id": str(row[0]), "model_name": body.model_name}


@router.patch("/models/{model_id}")
async def patch_model(
    model_id: uuid.UUID,
    body: ModelPatch,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    sets, params = [], {"id": model_id}
    for field_name in ("role", "priority", "context_window", "max_output_tokens", "enabled"):
        value = getattr(body, field_name)
        if value is not None:
            sets.append(f"{field_name} = :{field_name}")
            params[field_name] = value
    if not sets:
        return {"updated": False}
    await session.execute(
        text(f"UPDATE ai_search.ai_models SET {', '.join(sets)}, updated_at=now() WHERE id=:id"),
        params,
    )
    await session.commit()
    return {"updated": True}


@router.delete("/models/{model_id}", status_code=204)
async def delete_model(
    model_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(text("DELETE FROM ai_search.ai_models WHERE id = :id"), {"id": model_id})
    await session.commit()


# ---------- credentials (write-only) ----------


class CredentialIn(BaseModel):
    provider_id: uuid.UUID
    label: str = Field(default="default", max_length=100)
    api_key: str = Field(min_length=8, max_length=500)
    priority: int = 0


class CredentialPatch(BaseModel):
    label: str | None = None
    priority: int | None = None
    status: str | None = None  # active | disabled


@router.get("/credentials")
async def list_credentials(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT c.id, c.provider_id, p.name AS provider, c.label, c.masked_hint, "
                    "c.priority, c.status, c.created_at "
                    "FROM ai_search.provider_credentials c "
                    "JOIN ai_search.ai_providers p ON p.id = c.provider_id ORDER BY p.name, c.priority"
                )
            )
        )
        .mappings()
        .all()
    )
    return {"credentials": [dict(r) for r in rows]}


@router.post("/credentials", status_code=201)
async def create_credential(
    body: CredentialIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    try:
        ciphertext = crypto.encrypt_secret(body.api_key)
    except RuntimeError as exc:
        raise HTTPException(status_code=503, detail=str(exc)) from exc
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.provider_credentials "
                "(provider_id, label, ciphertext, masked_hint, priority, status) "
                "VALUES (:p, :l, :c, :h, :pr, 'active') RETURNING id"
            ),
            {
                "p": body.provider_id,
                "l": body.label,
                "c": ciphertext,
                "h": crypto.mask_hint(body.api_key),
                "pr": body.priority,
            },
        )
    ).first()
    await session.commit()
    return {"id": str(row[0]), "masked_hint": crypto.mask_hint(body.api_key)}


@router.patch("/credentials/{credential_id}")
async def patch_credential(
    credential_id: uuid.UUID,
    body: CredentialPatch,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    sets, params = [], {"id": credential_id}
    for field_name in ("label", "priority", "status"):
        value = getattr(body, field_name)
        if value is not None:
            if field_name == "status" and value not in ("active", "disabled"):
                raise HTTPException(status_code=422, detail="status must be active or disabled")
            sets.append(f"{field_name} = :{field_name}")
            params[field_name] = value
    if not sets:
        return {"updated": False}
    await session.execute(
        text(
            f"UPDATE ai_search.provider_credentials SET {', '.join(sets)}, "
            "updated_at=now() WHERE id=:id"
        ),
        params,
    )
    await session.commit()
    return {"updated": True}


@router.delete("/credentials/{credential_id}", status_code=204)
async def delete_credential(
    credential_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.provider_credentials WHERE id = :id"), {"id": credential_id}
    )
    await session.commit()


# ---------- content sources ----------


def _encrypt_source_config(config: dict) -> dict:
    """Encrypt config.api_key before persisting (stored as 'enc:<fernet>')."""
    from app.core import crypto

    cfg = dict(config)
    key = cfg.get("api_key")
    if isinstance(key, str) and key and not key.startswith("enc:"):
        try:
            cfg["api_key"] = "enc:" + crypto.encrypt_secret(key)
        except RuntimeError:
            raise HTTPException(status_code=503, detail="PROVIDER_KEY_MASTER_KEY not configured")
    return cfg


def _mask_source_config(config) -> dict:
    """Return a copy of source config with api_key masked for API responses."""
    import json as _json

    from app.core import crypto

    if isinstance(config, str):
        try:
            config = _json.loads(config)
        except ValueError:
            return {}
    if not isinstance(config, dict):
        return {}
    cfg = dict(config)
    key = cfg.get("api_key")
    if isinstance(key, str) and key:
        if key.startswith("enc:"):
            try:
                cfg["api_key"] = crypto.mask_hint(crypto.decrypt_secret(key[4:]))
            except Exception:  # noqa: BLE001
                cfg["api_key"] = "****"
        else:
            cfg["api_key"] = crypto.mask_hint(key)
    return cfg


class SourceIn(BaseModel):
    name: str = Field(min_length=1, max_length=100)
    type: str = "blog"  # blog | json_feed
    base_url: str | None = None
    config: dict = Field(default_factory=dict)
    enabled: bool = True
    poll_interval_seconds: int = 300


class SourcePatch(BaseModel):
    base_url: str | None = None
    config: dict | None = None
    enabled: bool | None = None
    poll_interval_seconds: int | None = None


@router.get("/sources")
async def list_sources(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, name, type, base_url, config, enabled, poll_interval_seconds, "
                    "last_synced_at, last_status, last_error FROM ai_search.content_sources ORDER BY id"
                )
            )
        )
        .mappings()
        .all()
    )
    sources = []
    for r in rows:
        d = dict(r)
        d["config"] = _mask_source_config(d.get("config"))
        sources.append(d)
    return {"sources": sources}


@router.post("/sources", status_code=201)
async def create_source(
    body: SourceIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    if body.type not in ("blog", "json_feed"):
        raise HTTPException(status_code=422, detail="type must be blog or json_feed")
    import json as _json

    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.content_sources "
                "(name, type, base_url, config, enabled, poll_interval_seconds) "
                "VALUES (:n, :t, :b, CAST(:c AS jsonb), :e, :p) RETURNING id"
            ),
            {
                "n": body.name,
                "t": body.type,
                "b": body.base_url,
                "c": _json.dumps(_encrypt_source_config(body.config)),
                "e": body.enabled,
                "p": body.poll_interval_seconds,
            },
        )
    ).first()
    await session.commit()
    return {"id": str(row[0]), "name": body.name}


@router.patch("/sources/{source_id}")
async def patch_source(
    source_id: int,
    body: SourcePatch,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    import json as _json

    sets, params = [], {"id": source_id}
    for field_name in ("base_url", "enabled", "poll_interval_seconds"):
        value = getattr(body, field_name)
        if value is not None:
            sets.append(f"{field_name} = :{field_name}")
            params[field_name] = value
    if body.config is not None:
        sets.append("config = CAST(:config AS jsonb)")
        params["config"] = _json.dumps(_encrypt_source_config(body.config))
    if not sets:
        return {"updated": False}
    await session.execute(
        text(f"UPDATE ai_search.content_sources SET {', '.join(sets)} WHERE id=:id"), params
    )
    await session.commit()
    return {"updated": True}


@router.delete("/sources/{source_id}", status_code=204)
async def delete_source(
    source_id: int,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.content_sources WHERE id = :id"), {"id": source_id}
    )
    await session.commit()


# ---------- stats ----------


@router.get("/stats")
async def stats(session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)) -> dict:
    docs = (await session.execute(text("SELECT count(*) FROM ai_search.documents"))).scalar_one()
    chunks = (await session.execute(text("SELECT count(*) FROM ai_search.chunks"))).scalar_one()
    conversations = (
        await session.execute(text("SELECT count(*) FROM ai_search.conversations"))
    ).scalar_one()
    queries_24h = (
        await session.execute(
            text(
                "SELECT count(*) FROM ai_search.search_queries "
                "WHERE created_at > now() - interval '24 hours'"
            )
        )
    ).scalar_one()
    zero_results_24h = (
        await session.execute(
            text(
                "SELECT count(*) FROM ai_search.search_queries "
                "WHERE created_at > now() - interval '24 hours' AND result_count = 0"
            )
        )
    ).scalar_one()
    return {
        "documents": docs,
        "chunks": chunks,
        "conversations": conversations,
        "searches_24h": queries_24h,
        "zero_result_searches_24h": zero_results_24h,
    }


# ---------- curated answers ----------


class CuratedIn(BaseModel):
    pattern: str = Field(min_length=1, max_length=500)
    match_type: str = "contains"  # exact | contains | regex
    answer: str = Field(min_length=1, max_length=5000)
    sources: list = Field(default_factory=list)
    priority: int = 0
    enabled: bool = True


@router.get("/curated")
async def list_curated(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, pattern, match_type, answer, sources, priority, enabled "
                    "FROM ai_search.curated_answers ORDER BY priority DESC, id"
                )
            )
        )
        .mappings()
        .all()
    )
    return {"curated": [dict(r) for r in rows]}


@router.post("/curated", status_code=201)
async def create_curated(
    body: CuratedIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    import json as _json

    if body.match_type not in ("exact", "contains", "regex"):
        raise HTTPException(status_code=422, detail="match_type must be exact|contains|regex")
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.curated_answers "
                "(pattern, match_type, answer, sources, priority, enabled) "
                "VALUES (:p, :m, :a, CAST(:s AS jsonb), :pr, :e) RETURNING id"
            ),
            {
                "p": body.pattern,
                "m": body.match_type,
                "a": body.answer,
                "s": _json.dumps(body.sources),
                "pr": body.priority,
                "e": body.enabled,
            },
        )
    ).first()
    await session.commit()
    return {"id": row[0]}


@router.delete("/curated/{curated_id}", status_code=204)
async def delete_curated(
    curated_id: int,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.curated_answers WHERE id = :id"), {"id": curated_id}
    )
    await session.commit()


# ---------- synonyms ----------


class SynonymIn(BaseModel):
    term: str = Field(min_length=1, max_length=100)
    expansion: list[str] = Field(min_length=1)
    enabled: bool = True


@router.get("/synonyms")
async def list_synonyms(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, term, expansion, enabled FROM ai_search.query_synonyms ORDER BY term"
                )
            )
        )
        .mappings()
        .all()
    )
    return {"synonyms": [dict(r) for r in rows]}


@router.post("/synonyms", status_code=201)
async def create_synonym(
    body: SynonymIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.query_synonyms (term, expansion, enabled) "
                "VALUES (:t, :e, :en) ON CONFLICT (tenant_id, term) DO UPDATE SET "
                "expansion = EXCLUDED.expansion, enabled = EXCLUDED.enabled RETURNING id"
            ),
            {"t": body.term.lower(), "e": body.expansion, "en": body.enabled},
        )
    ).first()
    await session.commit()
    return {"id": row[0]}


@router.delete("/synonyms/{synonym_id}", status_code=204)
async def delete_synonym(
    synonym_id: int,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.query_synonyms WHERE id = :id"), {"id": synonym_id}
    )
    await session.commit()


# ---------- eval questions ----------


class EvalIn(BaseModel):
    question: str = Field(min_length=1, max_length=500)
    expected_url: str | None = None
    expected_title: str | None = None


@router.get("/eval-questions")
async def list_eval(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, question, expected_url, expected_title, enabled "
                    "FROM ai_search.eval_questions ORDER BY id"
                )
            )
        )
        .mappings()
        .all()
    )
    return {"questions": [dict(r) for r in rows]}


@router.post("/eval-questions", status_code=201)
async def create_eval(
    body: EvalIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.eval_questions (question, expected_url, expected_title) "
                "VALUES (:q, :u, :t) RETURNING id"
            ),
            {"q": body.question, "u": body.expected_url, "t": body.expected_title},
        )
    ).first()
    await session.commit()
    return {"id": row[0]}


@router.delete("/eval-questions/{eval_id}", status_code=204)
async def delete_eval(
    eval_id: int,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.eval_questions WHERE id = :id"), {"id": eval_id}
    )
    await session.commit()


# ---------- analytics: usage, unanswered, audit ----------


@router.get("/usage")
async def usage_stats(
    days: int = 30,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    from app.application.usage import usage_summary

    return await usage_summary(session, "default", days=min(days, 365))


@router.get("/unanswered")
async def unanswered_questions(
    days: int = 30,
    limit: int = 50,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    """Zero-result search queries — the content-gap board (feature 11.3)."""
    rows = (
        await session.execute(
            text(
                "SELECT query, count(*) AS n, max(created_at) AS last_seen "
                "FROM ai_search.search_queries "
                "WHERE result_count = 0 "
                "AND created_at > now() - make_interval(days => :d) "
                "GROUP BY query ORDER BY n DESC LIMIT :l"
            ),
            {"d": min(days, 365), "l": min(limit, 200)},
        )
    ).all()
    return {
        "unanswered": [{"query": r[0], "count": r[1], "last_seen": r[2].isoformat()} for r in rows]
    }


@router.get("/audit-logs")
async def audit_logs(
    limit: int = 100,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    rows = (
        (
            await session.execute(
                text(
                    "SELECT id, actor, action, capability_id, detail, created_at "
                    "FROM ai_search.audit_logs ORDER BY id DESC LIMIT :l"
                ),
                {"l": min(limit, 500)},
            )
        )
        .mappings()
        .all()
    )
    return {"logs": [dict(r) for r in rows]}


# ---------- governance rules (feature 1.8) ----------


class GovernanceRuleIn(BaseModel):
    rule_type: str = Field(pattern="^(include|exclude)$")
    field: str = Field(default="url", pattern="^(url|title)$")
    pattern: str = Field(min_length=1, max_length=500)
    enabled: bool = True


@router.get("/governance-rules")
async def list_governance_rules(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        await session.execute(
            text(
                "SELECT id, rule_type, field, pattern, enabled, created_at "
                "FROM ai_search.governance_rules WHERE tenant_id = 'default' "
                "ORDER BY id"
            )
        )
    ).all()
    return {
        "rules": [
            {
                "id": r[0],
                "rule_type": r[1],
                "field": r[2],
                "pattern": r[3],
                "enabled": r[4],
                "created_at": r[5].isoformat(),
            }
            for r in rows
        ]
    }


@router.post("/governance-rules", status_code=201)
async def create_governance_rule(
    body: GovernanceRuleIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.governance_rules "
                "(tenant_id, rule_type, field, pattern, enabled) "
                "VALUES ('default', :t, :f, :p, :e) RETURNING id"
            ),
            {"t": body.rule_type, "f": body.field, "p": body.pattern, "e": body.enabled},
        )
    ).first()
    await session.commit()
    return {"id": row[0]}


@router.delete("/governance-rules/{rule_id}", status_code=204)
async def delete_governance_rule(
    rule_id: int,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.governance_rules WHERE id = :id"), {"id": rule_id}
    )
    await session.commit()


# ---------- ranking rules (feature 3.9) ----------


class RankingRuleIn(BaseModel):
    kind: str = Field(pattern="^(boost|bury)$")
    match_field: str = Field(default="title", pattern="^(title|url|source|content_type)$")
    match_pattern: str = Field(min_length=1, max_length=500)
    weight: float = Field(default=1.0, ge=-10.0, le=10.0)
    enabled: bool = True


@router.get("/ranking-rules")
async def list_ranking_rules(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        await session.execute(
            text(
                "SELECT id, kind, match_field, match_pattern, weight, enabled, created_at "
                "FROM ai_search.ranking_rules WHERE tenant_id = 'default' ORDER BY id"
            )
        )
    ).all()
    return {
        "rules": [
            {
                "id": r[0],
                "kind": r[1],
                "match_field": r[2],
                "match_pattern": r[3],
                "weight": float(r[4]),
                "enabled": r[5],
                "created_at": r[6].isoformat(),
            }
            for r in rows
        ]
    }


@router.post("/ranking-rules", status_code=201)
async def create_ranking_rule(
    body: RankingRuleIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.ranking_rules "
                "(tenant_id, kind, match_field, match_pattern, weight, enabled) "
                "VALUES ('default', :k, :f, :p, :w, :e) RETURNING id"
            ),
            {
                "k": body.kind,
                "f": body.match_field,
                "p": body.match_pattern,
                "w": body.weight,
                "e": body.enabled,
            },
        )
    ).first()
    await session.commit()
    return {"id": row[0]}


@router.delete("/ranking-rules/{rule_id}", status_code=204)
async def delete_ranking_rule(
    rule_id: int,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.ranking_rules WHERE id = :id"), {"id": rule_id}
    )
    await session.commit()


# ---------- agent skills (feature 6.7) ----------


class SkillIn(BaseModel):
    name: str = Field(min_length=1, max_length=120)
    description: str = Field(default="", max_length=1000)
    content: str = Field(min_length=1, max_length=20000)
    enabled: bool = True


@router.get("/skills")
async def list_skills(
    session: AsyncSession = Depends(db_session), _admin=Depends(require_admin)
) -> dict:
    rows = (
        await session.execute(
            text(
                "SELECT id, name, description, enabled, created_at "
                "FROM ai_search.agent_skills WHERE tenant_id = 'default' ORDER BY name"
            )
        )
    ).all()
    return {
        "skills": [
            {
                "id": r[0],
                "name": r[1],
                "description": r[2],
                "enabled": r[3],
                "created_at": r[4].isoformat(),
            }
            for r in rows
        ]
    }


@router.post("/skills", status_code=201)
async def create_skill(
    body: SkillIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.agent_skills "
                "(tenant_id, name, description, content, enabled) "
                "VALUES ('default', :n, :d, :c, :e) "
                "ON CONFLICT (tenant_id, name) DO UPDATE SET "
                "description=EXCLUDED.description, content=EXCLUDED.content, "
                "enabled=EXCLUDED.enabled RETURNING id"
            ),
            {"n": body.name, "d": body.description, "c": body.content, "e": body.enabled},
        )
    ).first()
    await session.commit()
    return {"id": row[0]}


@router.delete("/skills/{skill_id}", status_code=204)
async def delete_skill(
    skill_id: int,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.agent_skills WHERE id = :id"), {"id": skill_id}
    )
    await session.commit()
