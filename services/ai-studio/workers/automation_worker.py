"""Automation worker skeleton — scheduled automations (S20+)."""
from __future__ import annotations

import asyncio

from app.core.logging import get_logger

logger = get_logger("workers.automation")


async def run(stop: asyncio.Event) -> None:
    logger.info("automation worker started (skeleton)")
    while not stop.is_set():
        await asyncio.sleep(60)
    logger.info("automation worker stopped")
