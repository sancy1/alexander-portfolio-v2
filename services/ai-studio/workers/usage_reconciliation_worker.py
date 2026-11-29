"""Usage reconciliation worker — ledger vs provider billing (S16+)."""
from __future__ import annotations

import asyncio

from app.core.logging import get_logger

logger = get_logger("workers.usage_reconciliation")


async def run(stop: asyncio.Event) -> None:
    logger.info("usage reconciliation worker started (skeleton)")
    while not stop.is_set():
        await asyncio.sleep(300)
    logger.info("usage reconciliation worker stopped")
