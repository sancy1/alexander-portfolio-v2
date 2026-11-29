"""Anthropic provider adapter (S12)."""
from __future__ import annotations

from collections.abc import AsyncIterator
from typing import Any

import httpx

from app.domain.providers.base import Completion, ModelCapabilities, Usage


class AnthropicProvider:
    name = "anthropic"

    def __init__(self, api_key: str | None = None, timeout: float = 60.0) -> None:
        self._api_key = api_key
        self._client = httpx.AsyncClient(
            base_url="https://api.anthropic.com",
            timeout=timeout,
            headers={
                "anthropic-version": "2023-06-01",
                "Content-Type": "application/json",
            },
        )
        self._context_windows = {
            "claude-sonnet-4-5": 200_000,
            "claude-opus-4-1": 200_000,
            "claude-haiku-4-5": 200_000,
        }

    def _headers(self, api_key: str | None = None) -> dict[str, str]:
        key = api_key or self._api_key
        if not key:
            raise ValueError("no API key configured for anthropic")
        return {"x-api-key": key}

    async def generate(
        self, model: str, prompt: str, *,
        max_tokens: int | None = None, temperature: float = 0.7,
        api_key: str | None = None, **kwargs: Any,
    ) -> Completion:
        body: dict[str, Any] = {
            "model": model,
            "max_tokens": max_tokens or 4096,
            "messages": [{"role": "user", "content": prompt}],
            "temperature": temperature,
        }
        body.update(kwargs)

        r = await self._client.post("/v1/messages", json=body,
                                    headers=self._headers(api_key))
        r.raise_for_status()
        data = r.json()
        text = "".join(block.get("text", "") for block in data.get("content", []))
        usage = data.get("usage", {})
        return Completion(
            text=text,
            model=model,
            prompt_tokens=usage.get("input_tokens", 0),
            completion_tokens=usage.get("output_tokens", 0),
            finish_reason=data.get("stop_reason"),
            raw=data,
        )

    async def stream(
        self, model: str, prompt: str, *,
        max_tokens: int | None = None, temperature: float = 0.7,
        api_key: str | None = None, **kwargs: Any,
    ) -> AsyncIterator[str]:
        body: dict[str, Any] = {
            "model": model,
            "max_tokens": max_tokens or 4096,
            "messages": [{"role": "user", "content": prompt}],
            "temperature": temperature,
            "stream": True,
        }
        body.update(kwargs)

        async with self._client.stream("POST", "/v1/messages", json=body,
                                       headers=self._headers(api_key)) as r:
            r.raise_for_status()
            async for line in r.aiter_lines():
                if not line.startswith("data: "):
                    continue
                import json
                try:
                    event = json.loads(line[6:])
                except json.JSONDecodeError:
                    continue
                if event.get("type") == "content_block_delta":
                    delta = event.get("delta", {})
                    if delta.get("type") == "text_delta" and delta.get("text"):
                        yield delta["text"]

    def count_tokens(self, text: str, model: str | None = None) -> int:
        return max(1, len(text) // 4)

    def get_context_window(self, model: str) -> int:
        return self._context_windows.get(model, 200_000)

    def get_usage(self, completion: Completion) -> Usage:
        total = completion.prompt_tokens + completion.completion_tokens
        return Usage(
            prompt_tokens=completion.prompt_tokens,
            completion_tokens=completion.completion_tokens,
            total_tokens=total,
        )

    async def validate_credentials(self, api_key: str) -> bool:
        try:
            r = await self._client.get("/v1/models", headers=self._headers(api_key))
            return r.status_code == 200
        except httpx.HTTPError:
            return False

    async def get_model_capabilities(self, model: str) -> ModelCapabilities:
        return ModelCapabilities(context_window=self.get_context_window(model))

    async def aclose(self) -> None:
        await self._client.aclose()
