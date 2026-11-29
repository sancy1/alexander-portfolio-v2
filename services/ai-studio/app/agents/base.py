"""Agent node protocol + pipeline registry (S16 skeleton)."""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any, Protocol


@dataclass
class AgentContext:
    """Shared state passed between pipeline nodes."""
    job_id: str
    user_id: str
    prompt: str
    role: str = "primary"
    data: dict[str, Any] = field(default_factory=dict)


class AgentNode(Protocol):
    name: str

    async def run(self, ctx: AgentContext) -> AgentContext: ...


# Canonical stage order (plan S15 state machine, condensed for v1 jobs)
PIPELINE_STAGES: list[str] = [
    "validating",
    "retrieving_context",
    "researching",
    "outlining",
    "drafting",
    "quality_check",
    "seo_processing",
    "saving_to_blog",
]


class NoopNode:
    """Skeleton node — records the stage and passes context through."""

    def __init__(self, name: str) -> None:
        self.name = name

    async def run(self, ctx: AgentContext) -> AgentContext:
        ctx.data.setdefault("stages_completed", []).append(self.name)
        return ctx


def build_pipeline() -> list[AgentNode]:
    return [NoopNode(stage) for stage in PIPELINE_STAGES]
