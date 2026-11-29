"""In-memory metrics for AI Studio (S19) — counters + gauges, /metrics snapshot."""
from __future__ import annotations

import threading
from dataclasses import dataclass, field
from datetime import UTC, datetime


@dataclass
class Metrics:
    """Thread-safe counters; process-local (per-instance) metrics."""

    requests_total: int = 0
    requests_by_status: dict[int, int] = field(default_factory=dict)
    jobs_enqueued: int = 0
    jobs_succeeded: int = 0
    jobs_failed: int = 0
    tokens_prompt: int = 0
    tokens_completion: int = 0
    provider_errors: int = 0
    blog_handoffs_ok: int = 0
    blog_handoffs_failed: int = 0
    started_at: datetime = field(default_factory=lambda: datetime.now(UTC))
    _lock: threading.Lock = field(default_factory=threading.Lock, repr=False)

    def incr(self, name: str, amount: int = 1, status: int | None = None) -> None:
        with self._lock:
            if name == "requests":
                self.requests_total += amount
                if status is not None:
                    self.requests_by_status[status] = self.requests_by_status.get(status, 0) + amount
            elif hasattr(self, name):
                setattr(self, name, getattr(self, name) + amount)

    def snapshot(self) -> dict:
        with self._lock:
            return {
                "requestsTotal": self.requests_total,
                "requestsByStatus": dict(self.requests_by_status),
                "jobsEnqueued": self.jobs_enqueued,
                "jobsSucceeded": self.jobs_succeeded,
                "jobsFailed": self.jobs_failed,
                "tokensPrompt": self.tokens_prompt,
                "tokensCompletion": self.tokens_completion,
                "providerErrors": self.provider_errors,
                "blogHandoffsOk": self.blog_handoffs_ok,
                "blogHandoffsFailed": self.blog_handoffs_failed,
                "uptimeSeconds": int((datetime.now(UTC) - self.started_at).total_seconds()),
            }


metrics = Metrics()
