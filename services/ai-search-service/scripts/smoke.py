"""Post-deploy smoke check for ai-search-service.

Usage:
    python scripts/smoke.py --base http://localhost:5293
    python scripts/smoke.py --base https://ai-search-service.onrender.com

Checks: health, readiness, public search, suggestions, widget.js, admin auth gate.
Exits non-zero on any failure. Read-only — does not mutate data.
"""
from __future__ import annotations

import argparse
import sys

import httpx


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--base", default="http://localhost:5293")
    args = parser.parse_args()
    base = args.base.rstrip("/")
    failures = 0

    def check(name: str, ok: bool, detail: str = "") -> None:
        nonlocal failures
        status = "PASS" if ok else "FAIL"
        if not ok:
            failures += 1
        print(f"[{status}] {name} {detail}")

    with httpx.Client(base_url=base, timeout=15) as client:
        r = client.get("/health")
        check("health", r.status_code == 200, f"({r.status_code})")

        r = client.get("/ready")
        check("ready", r.status_code == 200, f"({r.status_code})")

        r = client.post("/api/v1/search/query", json={"query": "test", "top_k": 3})
        check("search/query", r.status_code == 200, f"({r.status_code})")

        r = client.get("/api/v1/search/suggestions", params={"q": "te"})
        check("search/suggestions", r.status_code == 200, f"({r.status_code})")

        r = client.get("/widget.js")
        check("widget.js", r.status_code == 200 and "ais-root" in r.text, f"({r.status_code})")

        r = client.get("/admin")
        check("admin page", r.status_code == 200, f"({r.status_code})")

        # Admin API must reject unauthenticated calls.
        r = client.get("/api/v1/search/admin/stats")
        check("admin auth gate", r.status_code in (401, 403), f"({r.status_code})")

        # Knowledge push must reject missing API key.
        r = client.post("/api/v1/knowledge/documents", json={})
        check("knowledge auth gate", r.status_code in (401, 403), f"({r.status_code})")

    print(f"\n{failures} failure(s)")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
