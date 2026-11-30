"""OpenAI-compatible provider adapter (S12) â€” works for OpenAI, OpenRouter, Groq, etc."""

from __future__ import annotations

from collections.abc import AsyncIterator
from typing import Any

import httpx

from app.domain.providers.base import Completion, ModelCapabilities, Usage


class OpenAICompatProvider:
    name = "openai-compatible"

    def __init__(
        self,
        base_url: str = "https://api.openai.com/v1",
        api_key: str | None = None,
        timeout: float = 60.0,
    ) -> None:
        self._base_url = base_url.rstrip("/")
        self._api_key = api_key
        self._client = httpx.AsyncClient(
            base_url=self._base_url,
            timeout=timeout,
            event_hooks={"request": [self._ssrf_guard]},
        )
        # Rough fallback: ~4 chars/token
        self._context_windows: dict[str, int] = {}

    @staticmethod
    async def _ssrf_guard(request: httpx.Request) -> None:
        """Re-validate the target URL immediately before every request.

        Custom provider base_urls are user-supplied; registration-time DNS
        checks alone leave a rebinding TOCTOU window. Re-resolving here
        narrows it to the check→connect gap (residual risk documented in
        app/core/ssrf.py — full pinning requires a custom transport).
        """
        from app.core.ssrf import SsrfError, resolve_and_check

        try:
            resolve_and_check(str(request.url))
        except SsrfError as exc:
            raise httpx.RequestError(str(exc), request=request) from exc

    def _headers(self, api_key: str | None = None) -> dict[str, str]:
        key = api_key or self._api_key
        if not key:
            raise ValueError("no API key configured for provider")
        return {"Authorization": f"Bearer {key}", "Content-Type": "application/json"}

    async def generate(
        self,
        model: str,
        prompt: str,
        *,
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> Completion:
        body: dict[str, Any] = {
            "model": model,
            "messages": [{"role": "user", "content": prompt}],
            "temperature": temperature,
        }
        if max_tokens:
            body["max_tokens"] = max_tokens
        body.update(kwargs)

        r = await self._client.post("/chat/completions", json=body, headers=self._headers(api_key))
        r.raise_for_status()
        data = r.json()
        choice = data["choices"][0]
        usage = data.get("usage", {})
        return Completion(
            text=choice["message"]["content"],
            model=model,
            prompt_tokens=usage.get("prompt_tokens", 0),
            completion_tokens=usage.get("completion_tokens", 0),
            finish_reason=choice.get("finish_reason"),
            raw=data,
        )

    async def stream(
        self,
        model: str,
        prompt: str,
        *,
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> AsyncIterator[str]:
        body: dict[str, Any] = {
            "model": model,
            "messages": [{"role": "user", "content": prompt}],
            "temperature": temperature,
            "stream": True,
        }
        if max_tokens:
            body["max_tokens"] = max_tokens
        body.update(kwargs)

        async with self._client.stream(
            "POST", "/chat/completions", json=body, headers=self._headers(api_key)
        ) as r:
            r.raise_for_status()
            async for line in r.aiter_lines():
                if not line.startswith("data: "):
                    continue
                payload = line[6:]
                if payload == "[DONE]":
                    break
                import json

                try:
                    chunk = json.loads(payload)
                    delta = chunk["choices"][0].get("delta", {})
                    if delta.get("content"):
                        yield delta["content"]
                except (json.JSONDecodeError, KeyError, IndexError):
                    continue

    def count_tokens(self, text: str, model: str | None = None) -> int:
        return max(1, len(text) // 4)

    def get_context_window(self, model: str) -> int:
        return self._context_windows.get(model, 8192)

    def get_usage(self, completion: Completion) -> Usage:
        total = completion.prompt_tokens + completion.completion_tokens
        return Usage(
            prompt_tokens=completion.prompt_tokens,
            completion_tokens=completion.completion_tokens,
            total_tokens=total,
        )

    async def validate_credentials(self, api_key: str) -> bool:
        try:
            r = await self._client.get("/models", headers=self._headers(api_key))
            return r.status_code == 200
        except httpx.HTTPError:
            return False

    async def get_model_capabilities(self, model: str) -> ModelCapabilities:
        return ModelCapabilities(context_window=self.get_context_window(model))

    async def aclose(self) -> None:
        await self._client.aclose()
