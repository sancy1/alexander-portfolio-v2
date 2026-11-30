"""OpenAI-compatible provider — works for OpenAI, Groq, OpenRouter, Together, Ollama, LM Studio."""

from __future__ import annotations

import json
from collections.abc import AsyncIterator
from typing import Any

import httpx

from app.infrastructure.providers.base import Completion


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
        )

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
        messages: list[dict[str, str]],
        *,
        max_tokens: int | None = None,
        temperature: float = 0.7,
        api_key: str | None = None,
        **kwargs: Any,
    ) -> AsyncIterator[str]:
        body: dict[str, Any] = {
            "model": model,
            "messages": messages,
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
                try:
                    chunk = json.loads(payload)
                    delta = chunk["choices"][0].get("delta", {})
                    if delta.get("content"):
                        yield delta["content"]
                except (json.JSONDecodeError, KeyError, IndexError):
                    continue

    async def embed(
        self,
        model: str,
        texts: list[str],
        *,
        api_key: str | None = None,
    ) -> list[list[float]]:
        r = await self._client.post(
            "/embeddings",
            json={"model": model, "input": texts},
            headers=self._headers(api_key),
        )
        r.raise_for_status()
        data = r.json()
        return [item["embedding"] for item in data["data"]]

    async def validate_credentials(self, api_key: str) -> bool:
        try:
            r = await self._client.get("/models", headers=self._headers(api_key))
            return r.status_code == 200
        except httpx.HTTPError:
            return False

    async def aclose(self) -> None:
        await self._client.aclose()
