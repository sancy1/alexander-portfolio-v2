# AI Studio — Python 3.11 (uv preferred; pip works)
FROM python:3.11-slim-bookworm

WORKDIR /app

# System deps for asyncpg/cryptography
RUN apt-get update && apt-get install -y --no-install-recommends \
    gcc libpq-dev && rm -rf /var/lib/apt/lists/*

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY . .

# Run as non-root
RUN useradd --create-home --uid 10001 appuser && chown -R appuser:appuser /app
USER appuser

ENV PYTHONUNBUFFERED=1 \
    PYTHONDONTWRITEBYTECODE=1

EXPOSE 5291

CMD ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "5291"]
