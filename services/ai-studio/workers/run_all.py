"""Combined worker entrypoint (S45) — runs all ai-studio background loops.

Usage: python -m workers.run_all
Deploy as a single Render worker service (v2.1 X-15).
"""

from __future__ import annotations

import asyncio
import signal

from app.core.logging import get_logger
from workers import (
    automation_worker,
    blog_index_worker,
    cleanup_worker,
    generation_worker,
    usage_reconciliation_worker,
)

logger = get_logger("workers.run_all")

WORKERS = [
    generation_worker,
    automation_worker,
    blog_index_worker,
    cleanup_worker,
    usage_reconciliation_worker,
]


async def main() -> None:
    stop = asyncio.Event()
    loop = asyncio.get_running_loop()
    for sig in (signal.SIGINT, signal.SIGTERM):
        try:
            loop.add_signal_handler(sig, stop.set)
        except NotImplementedError:  # Windows
            pass

    tasks = [asyncio.create_task(w.run(stop), name=w.__name__) for w in WORKERS]
    logger.info("workers started", count=len(tasks))
    await stop.wait()
    for t in tasks:
        t.cancel()
    await asyncio.gather(*tasks, return_exceptions=True)
    logger.info("workers stopped")


if __name__ == "__main__":
    asyncio.run(main())
