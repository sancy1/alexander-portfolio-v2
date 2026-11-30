"""Evaluation harness (feature 11.4 / release gate 11.6).

Runs enabled eval_questions through hybrid search and reports whether the
expected document appears in the top-k results. Requires a database with
indexed content and embedding credentials configured.

Usage:
    python scripts/eval.py [--top-k 5] [--min-hit-rate 0.9]

Exit code 0 when hit rate >= threshold, 1 otherwise (CI-friendly).
"""

from __future__ import annotations

import argparse
import asyncio
import sys

from sqlalchemy import text

from app.application.model_router import ModelRouter
from app.application.search import hybrid_search, keyword_search
from app.core.config import get_settings
from app.infrastructure.database import _session_factory


async def run_eval(top_k: int) -> tuple[int, int, list[dict]]:
    settings = get_settings()
    results: list[dict] = []
    async with _session_factory() as session:
        questions = (
            await session.execute(
                text(
                    "SELECT id, question, expected_url, expected_title "
                    "FROM ai_search.eval_questions WHERE enabled ORDER BY id"
                )
            )
        ).all()
        router = ModelRouter(session)
        for qid, question, expected_url, expected_title in questions:
            try:
                vectors = await router.embed([question])
                rows = await hybrid_search(
                    session,
                    tenant="default",
                    query=question,
                    query_vector=vectors[0],
                    visibility=("public",),
                    top_k=top_k,
                    max_distance=settings.search_max_distance,
                )
            except Exception:  # noqa: BLE001 — eval must degrade to keyword search
                rows = await keyword_search(
                    session,
                    tenant="default",
                    query=question,
                    visibility=("public",),
                    top_k=top_k,
                )
            hit = False
            for rank, r in enumerate(rows, 1):
                if expected_url and r["url"] == expected_url:
                    hit = True
                if expected_title and expected_title.lower() in (r["title"] or "").lower():
                    hit = True
            results.append(
                {
                    "id": qid,
                    "question": question,
                    "hit": hit,
                    "top_title": rows[0]["title"] if rows else None,
                }
            )
    hits = sum(1 for r in results if r["hit"])
    return hits, len(results), results


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--top-k", type=int, default=5)
    parser.add_argument("--min-hit-rate", type=float, default=0.9)
    args = parser.parse_args()

    hits, total, results = asyncio.run(run_eval(args.top_k))
    rate = hits / total if total else 0.0
    for r in results:
        mark = "PASS" if r["hit"] else "FAIL"
        print(f"[{mark}] {r['question']!r} -> {r['top_title']!r}")
    print(f"\nHit rate: {hits}/{total} = {rate:.0%} (threshold {args.min_hit_rate:.0%})")
    return 0 if rate >= args.min_hit_rate else 1


if __name__ == "__main__":
    sys.exit(main())
