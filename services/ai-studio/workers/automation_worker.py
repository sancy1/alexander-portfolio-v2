"""Automation worker (S19) — enqueues jobs for due schedules."""

from __future__ import annotations

import asyncio

from app.application.automation_service import AutomationService
from app.application.plan_service import PlanService
from app.application.voice_service import VoiceService
from app.core.logging import get_logger
from app.infrastructure.database import _session_factory

logger = get_logger("workers.automation")

POLL_INTERVAL_SECONDS = 30.0


async def run(stop: asyncio.Event) -> None:
    logger.info("automation worker started")
    while not stop.is_set():
        try:
            async with _session_factory() as session:
                n = await AutomationService(session).run_due()
                if n:
                    logger.info("automation enqueued jobs", count=n)
            async with _session_factory() as session:
                plans = PlanService(session)
                started = await plans.run_due()
                synced = await plans.reconcile_runs()
                purged = await VoiceService(session).cleanup_expired()
                if started or synced or purged:
                    logger.info(
                        "automation plans tick",
                        started=started,
                        synced=synced,
                        voice_purged=purged,
                    )
        except asyncio.CancelledError:
            raise
        except Exception:
            logger.exception("automation worker iteration failed")
        await asyncio.sleep(POLL_INTERVAL_SECONDS)
    logger.info("automation worker stopped")
