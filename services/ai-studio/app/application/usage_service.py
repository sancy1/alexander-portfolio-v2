"""Usage ledger + free-tier allowance (S14).

- usage_ledger: append-only token/cost records per generation.
- free_usage_balances: atomic counters; reservation via conditional UPDATE
  so concurrent requests can't overspend.
- Limits (env): FREE_DAILY_TOKENS, FREE_MONTHLY_TOKENS, FREE_DAILY_JOBS.
  BYOK usage is not metered against free allowance.
"""

from __future__ import annotations

import os
import uuid
from dataclasses import dataclass
from datetime import date

import structlog
from sqlalchemy import text
from sqlalchemy.ext.asyncio import AsyncSession

logger = structlog.get_logger("usage_service")


def _env_int(name: str, default: int) -> int:
    try:
        return int(os.environ.get(name, str(default)))
    except ValueError:
        return default


def free_daily_tokens() -> int:
    return _env_int("FREE_DAILY_TOKENS", 100_000)


def free_monthly_tokens() -> int:
    return _env_int("FREE_MONTHLY_TOKENS", 1_000_000)


def free_daily_jobs() -> int:
    return _env_int("FREE_DAILY_JOBS", 50)


class UsageLimitExceeded(Exception):
    def __init__(self, code: str, message: str, retry_after_seconds: int | None = None):
        super().__init__(message)
        self.code = code
        self.retry_after_seconds = retry_after_seconds


@dataclass
class UsageSummary:
    daily_tokens_used: int
    monthly_tokens_used: int
    daily_jobs_used: int
    daily_token_limit: int
    monthly_token_limit: int
    daily_job_limit: int


class UsageService:
    def __init__(self, session: AsyncSession) -> None:
        self._session = session

    async def record_usage(
        self,
        user_id: uuid.UUID,
        provider: str,
        model: str,
        prompt_tokens: int,
        completion_tokens: int,
        job_id: uuid.UUID | None = None,
        source: str = "platform",
        cost_usd: float = 0.0,
    ) -> None:
        """Append to ledger + bump balance counters atomically."""
        total = prompt_tokens + completion_tokens
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.usage_ledger
                    (user_id, job_id, provider, model, prompt_tokens,
                     completion_tokens, total_tokens, cost_usd, source)
                VALUES (:uid, :job, :provider, :model, :pt, :ct, :total, :cost, :source)
                """
            ),
            {
                "uid": user_id,
                "job": job_id,
                "provider": provider,
                "model": model,
                "pt": prompt_tokens,
                "ct": completion_tokens,
                "total": total,
                "cost": cost_usd,
                "source": source,
            },
        )
        if source == "platform":
            await self._bump_balance(user_id, total, 1)

    async def _bump_balance(self, user_id: uuid.UUID, tokens: int, jobs: int) -> None:
        today = date.today()
        month_start = today.replace(day=1)
        await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.free_usage_balances
                    (user_id, daily_tokens_used, monthly_tokens_used,
                     daily_jobs_used, daily_period, monthly_period)
                VALUES (:uid, :tokens, :tokens, :jobs, :today, :month)
                ON CONFLICT (user_id) DO UPDATE SET
                    daily_tokens_used = CASE
                        WHEN free_usage_balances.daily_period < :today
                        THEN EXCLUDED.daily_tokens_used
                        ELSE free_usage_balances.daily_tokens_used + EXCLUDED.daily_tokens_used
                    END,
                    monthly_tokens_used = CASE
                        WHEN free_usage_balances.monthly_period < :month
                        THEN EXCLUDED.monthly_tokens_used
                        ELSE free_usage_balances.monthly_tokens_used + EXCLUDED.monthly_tokens_used
                    END,
                    daily_jobs_used = CASE
                        WHEN free_usage_balances.daily_period < :today
                        THEN EXCLUDED.daily_jobs_used
                        ELSE free_usage_balances.daily_jobs_used + EXCLUDED.daily_jobs_used
                    END,
                    daily_period = :today,
                    monthly_period = :month,
                    updated_at = now()
                """
            ),
            {"uid": user_id, "tokens": tokens, "jobs": jobs, "today": today, "month": month_start},
        )

    async def check_allowance(self, user_id: uuid.UUID, estimated_tokens: int = 0) -> None:
        """Raise UsageLimitExceeded if the next request would exceed free limits."""
        summary = await self.get_summary(user_id)
        if summary.daily_jobs_used >= free_daily_jobs():
            raise UsageLimitExceeded(
                "DAILY_JOB_LIMIT", "Daily job limit reached", retry_after_seconds=3600
            )
        if summary.daily_tokens_used + estimated_tokens > free_daily_tokens():
            raise UsageLimitExceeded(
                "DAILY_TOKEN_LIMIT", "Daily token limit reached", retry_after_seconds=3600
            )
        if summary.monthly_tokens_used + estimated_tokens > free_monthly_tokens():
            raise UsageLimitExceeded(
                "MONTHLY_TOKEN_LIMIT", "Monthly token limit reached", retry_after_seconds=86400
            )

    async def reserve_job_slot(self, user_id: uuid.UUID) -> None:
        """Atomic daily-job reservation — call before enqueueing a job."""
        today = date.today()
        result = await self._session.execute(
            text(
                """
                INSERT INTO ai_studio.free_usage_balances
                    (user_id, daily_jobs_used, daily_period, monthly_period)
                VALUES (:uid, 1, :today, date_trunc('month', :today)::date)
                ON CONFLICT (user_id) DO UPDATE SET
                    daily_jobs_used = CASE
                        WHEN free_usage_balances.daily_period < :today THEN 1
                        ELSE free_usage_balances.daily_jobs_used + 1
                    END,
                    daily_period = :today,
                    monthly_period = date_trunc('month', :today)::date,
                    updated_at = now()
                WHERE free_usage_balances.daily_period < :today
                   OR free_usage_balances.daily_jobs_used < :limit
                RETURNING daily_jobs_used
                """
            ),
            {"uid": user_id, "today": today, "limit": free_daily_jobs()},
        )
        row = result.first()
        if row is None:
            raise UsageLimitExceeded(
                "DAILY_JOB_LIMIT", "Daily job limit reached", retry_after_seconds=3600
            )

    async def get_summary(self, user_id: uuid.UUID) -> UsageSummary:
        result = await self._session.execute(
            text(
                """
                SELECT daily_tokens_used, monthly_tokens_used, daily_jobs_used
                FROM ai_studio.free_usage_balances WHERE user_id = :uid
                """
            ),
            {"uid": user_id},
        )
        row = result.first()
        if not row:
            return UsageSummary(
                0, 0, 0, free_daily_tokens(), free_monthly_tokens(), free_daily_jobs()
            )
        return UsageSummary(
            daily_tokens_used=row[0],
            monthly_tokens_used=row[1],
            daily_jobs_used=row[2],
            daily_token_limit=free_daily_tokens(),
            monthly_token_limit=free_monthly_tokens(),
            daily_job_limit=free_daily_jobs(),
        )

    async def get_recent_usage(self, user_id: uuid.UUID, limit: int = 20) -> list[dict]:
        result = await self._session.execute(
            text(
                """
                SELECT id, provider, model, prompt_tokens, completion_tokens,
                       total_tokens, cost_usd, source, created_at
                FROM ai_studio.usage_ledger
                WHERE user_id = :uid ORDER BY created_at DESC LIMIT :lim
                """
            ),
            {"uid": user_id, "lim": limit},
        )
        return [
            {
                "id": str(r[0]),
                "provider": r[1],
                "model": r[2],
                "promptTokens": r[3],
                "completionTokens": r[4],
                "totalTokens": r[5],
                "costUsd": float(r[6]),
                "source": r[7],
                "createdAt": r[8].isoformat() if r[8] else None,
            }
            for r in result.all()
        ]
