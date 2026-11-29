"""Agent pipeline skeleton (S16) — stage nodes for generation jobs.

Each node is a checkpointed stage; real LLM work lands in S17/S18.
Pipeline order mirrors the plan's state machine, adapted to the
generation_jobs lifecycle (queued → running → succeeded/failed).
"""
