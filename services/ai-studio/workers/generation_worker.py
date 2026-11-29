"""Generation worker (S15) — polls generation_jobs, executes via ModelRouter."""

from __future__ import annotations

import asyncio

from app.application.job_service import JobService
from app.core.logging import get_logger
from app.infrastructure.database import _session_factory

logger = get_logger("workers.generation")

POLL_INTERVAL_SECONDS = 2.0
RECONCILE_EVERY = 30  # iterations (~60s)


async def run(stop: asyncio.Event) -> None:
    """Poll for queued jobs until shutdown; reconcile blog handoffs periodically."""
    logger.info("generation worker started")
    iterations = 0
    while not stop.is_set():
        try:
            async with _session_factory() as session:
                svc = JobService(session)
                job = await svc.claim_next()
                if job is None:
                    iterations += 1
                    if iterations % RECONCILE_EVERY == 0:
                        try:
                            n = await svc.reconcile_handoffs()
                            if n:
                                logger.info("reconciled blog handoffs", count=n)
                        except Exception:  # noqa: BLE001 — reconciliation is best-effort
                            logger.exception("handoff reconciliation failed")
                    await asyncio.sleep(POLL_INTERVAL_SECONDS)
                    continue
                logger.info("claimed job", job_id=str(job["id"]))
                await svc.execute_job(job)
        except asyncio.CancelledError:
            raise
        except Exception:  # worker must survive transient DB errors
            logger.exception("generation worker iteration failed")
            await asyncio.sleep(POLL_INTERVAL_SECONDS)
    logger.info("generation worker stopped")
