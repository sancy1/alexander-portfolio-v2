"""Cleanup worker — expired jobs, rotated keys, stale sessions (S13+)."""
from __future__ import annotations

import asyncio

from app.core.logging import get_logger

logger = get_logger("workers.cleanup")


async def run(stop: asyncio.Event) -> None:
    logger.info("cleanup worker started (skeleton)")
    while not stop.is_set():
        await asyncio.sleep(3600)
    logger.info("cleanup worker stopped")
