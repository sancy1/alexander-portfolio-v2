"""Generation worker skeleton — processes ai_studio.jobs (S15+)."""
from __future__ import annotations

import asyncio

from app.core.logging import get_logger

logger = get_logger("workers.generation")


async def run(stop: asyncio.Event) -> None:
    """Placeholder loop; real job processing lands in S15."""
    logger.info("generation worker started (skeleton)")
    while not stop.is_set():
        await asyncio.sleep(30)
    logger.info("generation worker stopped")
