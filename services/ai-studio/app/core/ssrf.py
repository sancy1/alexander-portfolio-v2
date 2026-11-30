"""SSRF guard (S33) — v2.1 §10.3.

Layers, applied to every outbound fetch and every redirect hop:
  1. Scheme allowlist (https only).
  2. Hostname blocklist (localhost, cloud metadata, internal names).
  3. Literal-IP rejection (private/loopback/link-local/reserved/multicast).
  4. DNS resolution — EVERY resolved address must be public.
  5. DNS pinning — the fetcher connects to the validated IP while keeping
     the original hostname for SNI/Host, so a rebinding attacker cannot
     swap the answer between check and connect.

Redirects are re-validated hop-by-hop by the caller (max 3 hops).
"""

from __future__ import annotations

import ipaddress
import socket
from urllib.parse import urlparse


class SsrfError(Exception):
    """URL failed SSRF validation."""


_BLOCKED_HOSTNAMES = {
    "localhost",
    "metadata.google.internal",
    "169.254.169.254",
    "metadata",
    "instance-data",
    "instance-data.ec2.internal",
}

_ALLOWED_SCHEMES = {"https"}


def _is_public_ip(ip: ipaddress.IPv4Address | ipaddress.IPv6Address) -> bool:
    return not (
        ip.is_private
        or ip.is_loopback
        or ip.is_link_local
        or ip.is_multicast
        or ip.is_reserved
        or ip.is_unspecified
    )


def check_url_safe(url: str) -> str:
    """Static checks only (scheme, hostname, literal IP). Returns normalized URL."""
    parsed = urlparse(url)
    if parsed.scheme not in _ALLOWED_SCHEMES:
        raise SsrfError("only https URLs are allowed")
    host = parsed.hostname or ""
    if not host:
        raise SsrfError("missing hostname")
    if host.lower() in _BLOCKED_HOSTNAMES:
        raise SsrfError("blocked hostname")
    if parsed.username or parsed.password:
        raise SsrfError("credentials in URL not allowed")
    if parsed.port not in (None, 443):
        raise SsrfError("only port 443 is allowed")
    try:
        ip = ipaddress.ip_address(host)
        if not _is_public_ip(ip):
            raise SsrfError("private/reserved IP not allowed")
    except ValueError:
        pass  # hostname — DNS checked in resolve_and_pin
    return url


def resolve_and_pin(url: str, resolver=socket.getaddrinfo) -> tuple[str, str]:
    """Validate URL + resolve DNS; return (url, pinned_ip).

    Every address the hostname resolves to must be public — a single private
    answer rejects the URL (defeats round-robin rebinding).
    """
    check_url_safe(url)
    host = urlparse(url).hostname or ""
    try:
        infos = resolver(host, 443, type=socket.SOCK_STREAM)
    except socket.gaierror as exc:
        raise SsrfError("DNS resolution failed") from exc
    if not infos:
        raise SsrfError("DNS resolution returned no addresses")

    pinned: str | None = None
    for info in infos:
        ip = ipaddress.ip_address(info[4][0])
        if not _is_public_ip(ip):
            raise SsrfError("hostname resolves to private/reserved address")
        if pinned is None:
            pinned = str(ip)
    if pinned is None:  # pragma: no cover — guarded by `not infos` above
        raise SsrfError("DNS resolution returned no addresses")
    return url, pinned


def resolve_and_check(url: str, resolver=socket.getaddrinfo) -> str:
    """Back-compat wrapper: validate + resolve, return URL."""
    return resolve_and_pin(url, resolver=resolver)[0]
