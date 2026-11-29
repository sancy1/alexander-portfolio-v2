"""SSRF-safe URL checker stub (S11) — full DNS pinning lands in S33.

Current protections: scheme allowlist (https only), hostname blocklist
(localhost, loopback, link-local, cloud metadata, private ranges by literal IP).
"""

from __future__ import annotations

import ipaddress
import socket
from urllib.parse import urlparse


class SsrfError(Exception):
    pass


_BLOCKED_HOSTNAMES = {
    "localhost",
    "metadata.google.internal",
    "169.254.169.254",
    "metadata",
    "instance-data",
}


def check_url_safe(url: str) -> str:
    """Validate a URL for outbound fetches. Returns normalized URL or raises SsrfError."""
    parsed = urlparse(url)
    if parsed.scheme != "https":
        raise SsrfError("only https URLs are allowed")
    host = parsed.hostname or ""
    if not host:
        raise SsrfError("missing hostname")
    if host.lower() in _BLOCKED_HOSTNAMES:
        raise SsrfError("blocked hostname")

    # Literal IP check
    try:
        ip = ipaddress.ip_address(host)
        if (
            ip.is_private
            or ip.is_loopback
            or ip.is_link_local
            or ip.is_multicast
            or ip.is_reserved
            or ip.is_unspecified
        ):
            raise SsrfError("private/reserved IP not allowed")
    except ValueError:
        pass  # hostname, not literal IP — DNS resolution deferred to S33

    return url


def resolve_and_check(url: str) -> str:
    """S33 stub: resolve hostname and reject private resolutions."""
    check_url_safe(url)
    host = urlparse(url).hostname or ""
    try:
        infos = socket.getaddrinfo(host, None)
    except socket.gaierror as exc:
        raise SsrfError("DNS resolution failed") from exc
    for info in infos:
        ip = ipaddress.ip_address(info[4][0])
        if ip.is_private or ip.is_loopback or ip.is_link_local or ip.is_reserved:
            raise SsrfError("hostname resolves to private address")
    return url
