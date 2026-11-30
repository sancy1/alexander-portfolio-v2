"""Content source connectors — pull documents from other services via their APIs.

Each connector yields SourceDocument records. Services never share tables;
they expose HTTP APIs and this service consumes them. New services plug in by
registering a connector type + a content_sources row — no code coupling.
"""
