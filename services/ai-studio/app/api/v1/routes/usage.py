"""Usage endpoints (S14) — allowance context + recent ledger."""

from __future__ import annotations

from fastapi import APIRouter, Depends, Query
from sqlalchemy.ext.asyncio import AsyncSession

from app.api.v1.dependencies.auth import AuthUser, get_current_user
from app.application.usage_service import UsageService
from app.infrastructure.database import get_session

router = APIRouter(prefix="/api/v1/ai/usage", tags=["usage"])


def _svc(session: AsyncSession = Depends(get_session)) -> UsageService:
    return UsageService(session)


@router.get("")
async def get_usage(
    user: AuthUser = Depends(get_current_user),
    svc: UsageService = Depends(_svc),
):
    """Allowance context: tokens/jobs used vs free-tier limits."""
    s = await svc.get_summary(user.user_id)
    return {
        "dailyTokensUsed": s.daily_tokens_used,
        "monthlyTokensUsed": s.monthly_tokens_used,
        "dailyJobsUsed": s.daily_jobs_used,
        "limits": {
            "dailyTokens": s.daily_token_limit,
            "monthlyTokens": s.monthly_token_limit,
            "dailyJobs": s.daily_job_limit,
        },
    }


@router.get("/context")
async def get_usage_context(
    limit: int = Query(default=20, le=100),
    user: AuthUser = Depends(get_current_user),
    svc: UsageService = Depends(_svc),
):
    """Allowance + recent ledger entries."""
    s = await svc.get_summary(user.user_id)
    recent = await svc.get_recent_usage(user.user_id, limit)
    return {
        "allowance": {
            "dailyTokensUsed": s.daily_tokens_used,
            "monthlyTokensUsed": s.monthly_tokens_used,
            "dailyJobsUsed": s.daily_jobs_used,
            "limits": {
                "dailyTokens": s.daily_token_limit,
                "monthlyTokens": s.monthly_token_limit,
                "dailyJobs": s.daily_job_limit,
            },
        },
        "recent": recent,
    }
