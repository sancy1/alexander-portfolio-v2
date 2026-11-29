"""Secret redaction for structlog (S11) — BYOK keys, JWTs, provider keys never logged."""
from __future__ import annotations

import re

_SECRET_PATTERNS = [
    re.compile(r"sk-[A-Za-z0-9_\-]{10,}"),                    # OpenAI-style keys
    re.compile(r"sk-ant-[A-Za-z0-9_\-]{10,}"),                # Anthropic keys
    re.compile(r"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+"),  # JWTs
    re.compile(r"(?i)(api[_-]?key|secret|password|token|authorization)[\"'\s:=]+[^\s,}\]]{8,}"),
]


def redact_secrets(_, __, event_dict):
    """structlog processor: scrub secret-looking values from log events."""
    for key, value in list(event_dict.items()):
        if isinstance(value, str):
            for pattern in _SECRET_PATTERNS:
                value = pattern.sub("[REDACTED]", value)
            event_dict[key] = value
    return event_dict
