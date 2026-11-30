"""LangGraph agent workflow (blueprint 6.1/6.3): understand → retrieve → answer|decline.

The graph is deliberately bounded: no unbounded tool loops. rewrite/search/
generate are injected callables so the graph is testable without an LLM and
the model provider can be swapped. Conversation state is persisted by our own
conversations.state column; the Postgres checkpointer can be added when
langgraph-checkpoint-postgres is installed.
"""
from __future__ import annotations

from collections.abc import Callable
from typing import Any, TypedDict

from langgraph.graph import END, START, StateGraph


class AgentState(TypedDict, total=False):
    question: str
    history: list[str]
    rewritten: str
    chunks: list[dict[str, Any]]
    answer: str
    declined: bool
    citations: list[dict[str, Any]]


def build_agent(
    rewrite: Callable[[str, list[str]], str],
    search: Callable[[str], list[dict[str, Any]]],
    generate: Callable[[str, list[dict[str, Any]], list[str]], str],
    *,
    min_score: float = 0.0,
):
    """Compile the bounded agent graph.

    rewrite(question, history) -> standalone query string
    search(query) -> list of chunk dicts with at least 'score'
    generate(query, chunks, history) -> grounded answer text
    """

    def understand(state: AgentState) -> dict[str, Any]:
        return {"rewritten": rewrite(state["question"], state.get("history", []))}

    def retrieve(state: AgentState) -> dict[str, Any]:
        chunks = search(state["rewritten"])
        return {"chunks": chunks}

    def route(state: AgentState) -> str:
        chunks = state.get("chunks") or []
        if not chunks:
            return "decline"
        if min_score and max(float(c.get("score", 0.0)) for c in chunks) < min_score:
            return "decline"
        return "answer"

    def answer(state: AgentState) -> dict[str, Any]:
        text = generate(
            state["rewritten"], state.get("chunks") or [], state.get("history", [])
        )
        citations = [
            {"title": c.get("title"), "url": c.get("url"), "score": c.get("score")}
            for c in (state.get("chunks") or [])[:5]
        ]
        return {"answer": text, "citations": citations, "declined": False}

    def decline(state: AgentState) -> dict[str, Any]:
        return {
            "answer": "I couldn't find enough reliable information to answer that.",
            "declined": True,
            "citations": [],
        }

    graph = StateGraph(AgentState)
    graph.add_node("understand", understand)
    graph.add_node("retrieve", retrieve)
    graph.add_node("answer", answer)
    graph.add_node("decline", decline)
    graph.add_edge(START, "understand")
    graph.add_edge("understand", "retrieve")
    graph.add_conditional_edges("retrieve", route, ["answer", "decline"])
    graph.add_edge("answer", END)
    graph.add_edge("decline", END)
    return graph.compile()
