"""Analytics API — search quality metrics, alerts, feedback export."""
from __future__ import annotations

import uuid

from fastapi import APIRouter, Depends, Query
from pydantic import BaseModel, Field
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies import TENANT, db_session, require_admin
from app.application import analytics

router = APIRouter(prefix="/api/v1/analytics", tags=["analytics"])


@router.get("/search")
async def search_analytics(
    days: int = Query(default=30, ge=1, le=365),
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    """CTR, zero-result rate, satisfaction, top zero-result queries."""
    return await analytics.search_metrics(session, tenant=TENANT, days=days)


@router.get("/alerts")
async def list_alerts(
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    rows = (
        await session.execute(
            text(
                "SELECT id, metric, comparator, threshold, window_days, enabled "
                "FROM ai_search.alert_rules WHERE tenant_id = :t ORDER BY created_at"
            ),
            {"t": TENANT},
        )
    ).all()
    return {
        "rules": [
            {"id": str(r[0]), "metric": r[1], "comparator": r[2],
             "threshold": float(r[3]), "window_days": r[4], "enabled": r[5]}
            for r in rows
        ]
    }


class AlertRuleIn(BaseModel):
    metric: str = Field(pattern="^(ctr|zero_result_rate|satisfaction|searches)$")
    comparator: str = Field(pattern="^(lt|gt|eq)$")
    threshold: float
    window_days: int = Field(default=30, ge=1, le=365)
    enabled: bool = True


@router.post("/alerts", status_code=201)
async def create_alert(
    body: AlertRuleIn,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    row = (
        await session.execute(
            text(
                "INSERT INTO ai_search.alert_rules "
                "(tenant_id, metric, comparator, threshold, window_days, enabled) "
                "VALUES (:t, :m, :c, :th, :w, :e) RETURNING id"
            ),
            {"t": TENANT, "m": body.metric, "c": body.comparator,
             "th": body.threshold, "w": body.window_days, "e": body.enabled},
        )
    ).first()
    await session.commit()
    return {"id": str(row[0])}


@router.delete("/alerts/{rule_id}", status_code=204)
async def delete_alert(
    rule_id: uuid.UUID,
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> None:
    await session.execute(
        text("DELETE FROM ai_search.alert_rules WHERE id = :id AND tenant_id = :t"),
        {"id": rule_id, "t": TENANT},
    )
    await session.commit()


@router.post("/alerts/evaluate")
async def evaluate_alerts(
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    """Run alert evaluation now; returns rules that fired."""
    fired = await analytics.check_alert_rules(session, tenant=TENANT)
    return {"fired": fired}


@router.get("/feedback/export")
async def export_feedback(
    limit: int = Query(default=1000, ge=1, le=10000),
    session: AsyncSession = Depends(db_session),
    _admin=Depends(require_admin),
) -> dict:
    rows = await analytics.export_feedback(session, tenant=TENANT, limit=limit)
    return {"feedback": rows, "count": len(rows)}
