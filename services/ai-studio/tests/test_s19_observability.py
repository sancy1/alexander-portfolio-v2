"""S19 tests: metrics counters + rate limit middleware."""

from __future__ import annotations

import os

os.environ["DATABASE_URL"] = "postgresql+asyncpg://u:p@localhost/db"
os.environ["JWT_SECRET"] = "test-secret-key-that-is-at-least-32-chars-long!!"
os.environ["INTER_SERVICE_API_KEY"] = "test-api-key"

from app.core.metrics import Metrics  # noqa: E402
from app.core.ratelimit import RateLimitMiddleware  # noqa: E402


def test_metrics_snapshot():
    m = Metrics()
    m.incr("jobs_enqueued")
    m.incr("jobs_succeeded")
    m.incr("tokens_prompt", 100)
    m.incr("requests", status=200)
    snap = m.snapshot()
    assert snap["jobsEnqueued"] == 1
    assert snap["tokensPrompt"] == 100
    assert snap["requestsByStatus"][200] == 1
    assert snap["uptimeSeconds"] >= 0


class _FakeApp:
    def __init__(self):
        self.calls = 0

    async def __call__(self, scope, receive, send):
        self.calls += 1


def _request(path="/api/v1/ai/jobs", method="POST", host="1.2.3.4"):
    class R:
        pass

    r = R()
    r.url = type("U", (), {"path": path})()
    r.method = method
    r.client = type("C", (), {"host": host})()
    r.state = type("S", (), {})()
    return r


async def _ok(request):
    from starlette.responses import JSONResponse

    return JSONResponse({"ok": True})


import pytest  # noqa: E402


@pytest.mark.asyncio
async def test_ratelimit_allows_under_limit():
    mw = RateLimitMiddleware(_FakeApp(), limit_per_minute=3)
    for _ in range(3):
        resp = await mw.dispatch(_request(), _ok)
        assert resp.status_code == 200


@pytest.mark.asyncio
async def test_ratelimit_blocks_over_limit():
    mw = RateLimitMiddleware(_FakeApp(), limit_per_minute=2)
    await mw.dispatch(_request(), _ok)
    await mw.dispatch(_request(), _ok)
    resp = await mw.dispatch(_request(), _ok)
    assert resp.status_code == 429
    assert resp.headers["Retry-After"] == "60"


@pytest.mark.asyncio
async def test_ratelimit_skips_get_and_non_ai():
    mw = RateLimitMiddleware(_FakeApp(), limit_per_minute=1)
    for _ in range(5):
        await mw.dispatch(_request(method="GET"), _ok)
        await mw.dispatch(_request(path="/health"), _ok)
