"""S14 tests: usage ledger recording, allowance checks, job reservation."""

from __future__ import annotations

import os
import uuid
from unittest.mock import AsyncMock, MagicMock

import pytest

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"
os.environ["FREE_DAILY_TOKENS"] = "1000"
os.environ["FREE_MONTHLY_TOKENS"] = "10000"
os.environ["FREE_DAILY_JOBS"] = "5"


@pytest.fixture(autouse=True)
def _limits(monkeypatch):
    monkeypatch.setenv("FREE_DAILY_TOKENS", "1000")
    monkeypatch.setenv("FREE_MONTHLY_TOKENS", "10000")
    monkeypatch.setenv("FREE_DAILY_JOBS", "5")


from app.application import usage_service  # noqa: E402
from app.application.usage_service import UsageLimitExceeded, UsageService  # noqa: E402


def _svc_with_summary(summary_row):
    """Session mock: get_summary returns canned row; execute is no-op."""
    session = AsyncMock()
    result = MagicMock()
    result.first.return_value = summary_row
    session.execute = AsyncMock(return_value=result)
    return UsageService(session), session


@pytest.mark.asyncio
async def test_record_usage_inserts_ledger_and_bumps_balance():
    svc, session = _svc_with_summary(None)
    uid = uuid.uuid4()
    await svc.record_usage(uid, "openai", "gpt-4o-mini", 100, 50, source="platform")
    # Two executes: ledger INSERT + balance upsert
    assert session.execute.await_count == 2


@pytest.mark.asyncio
async def test_record_usage_byok_skips_balance():
    svc, session = _svc_with_summary(None)
    await svc.record_usage(uuid.uuid4(), "groq", "m", 10, 10, source="byok")
    assert session.execute.await_count == 1  # ledger only


@pytest.mark.asyncio
async def test_check_allowance_passes_under_limits():
    row = (100, 500, 2)  # daily_tokens, monthly_tokens, daily_jobs
    svc, _ = _svc_with_summary(row)
    await svc.check_allowance(uuid.uuid4(), estimated_tokens=100)  # no raise


@pytest.mark.asyncio
async def test_check_allowance_daily_token_limit():
    row = (950, 500, 2)
    svc, _ = _svc_with_summary(row)
    with pytest.raises(UsageLimitExceeded) as ei:
        await svc.check_allowance(uuid.uuid4(), estimated_tokens=100)
    assert ei.value.code == "DAILY_TOKEN_LIMIT"


@pytest.mark.asyncio
async def test_check_allowance_monthly_token_limit():
    row = (100, 9950, 2)
    svc, _ = _svc_with_summary(row)
    with pytest.raises(UsageLimitExceeded) as ei:
        await svc.check_allowance(uuid.uuid4(), estimated_tokens=100)
    assert ei.value.code == "MONTHLY_TOKEN_LIMIT"


@pytest.mark.asyncio
async def test_check_allowance_daily_job_limit():
    row = (10, 100, 5)
    svc, _ = _svc_with_summary(row)
    with pytest.raises(UsageLimitExceeded) as ei:
        await svc.check_allowance(uuid.uuid4())
    assert ei.value.code == "DAILY_JOB_LIMIT"


@pytest.mark.asyncio
async def test_reserve_job_slot_success():
    session = AsyncMock()
    result = MagicMock()
    result.first.return_value = (3,)  # RETURNING daily_jobs_used
    session.execute = AsyncMock(return_value=result)
    svc = UsageService(session)
    await svc.reserve_job_slot(uuid.uuid4())  # no raise


@pytest.mark.asyncio
async def test_reserve_job_slot_exhausted():
    session = AsyncMock()
    result = MagicMock()
    result.first.return_value = None  # WHERE clause filtered out -> limit hit
    session.execute = AsyncMock(return_value=result)
    svc = UsageService(session)
    with pytest.raises(UsageLimitExceeded) as ei:
        await svc.reserve_job_slot(uuid.uuid4())
    assert ei.value.code == "DAILY_JOB_LIMIT"


def test_env_limits_loaded():
    assert usage_service.free_daily_tokens() == 1000
    assert usage_service.free_monthly_tokens() == 10000
    assert usage_service.free_daily_jobs() == 5


def test_env_limits_defaults(monkeypatch):
    monkeypatch.delenv("FREE_DAILY_TOKENS", raising=False)
    monkeypatch.delenv("FREE_MONTHLY_TOKENS", raising=False)
    monkeypatch.delenv("FREE_DAILY_JOBS", raising=False)
    assert usage_service.free_daily_tokens() == 100_000
    assert usage_service.free_monthly_tokens() == 1_000_000
    assert usage_service.free_daily_jobs() == 50
