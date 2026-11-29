# Oracle Cloud Backend Deployment

All backend services deploy as Docker containers on a single Oracle Cloud VM
(Always Free tier eligible: VM.Standard.E2.1.Micro x2 or Ampere A1).
Each service keeps its own port and internal DNS name; the API gateway fronts them.

## Architecture

```
Internet → api-gateway :80 → auth-service :8080
                         → notification-service :8081
                         → ai-studio :5291
                         → risk-service :5292
                         → blog-service :5293
                         → landing-page-service :5294
```

External dependencies stay managed: PostgreSQL (Neon/Aiven/OCI Database),
Redis, Kafka, RabbitMQ — configured per service via env files. Nothing is
hardcoded; every URL/host comes from env vars.

## One-time VM setup

```bash
# 1. Create Ubuntu 22.04/24.04 VM in Oracle Cloud (VNIC with public IP)
# 2. Open ports 80 (and 443 later for TLS) in the Security List + iptables
sudo iptables -I INPUT 6 -m state --state NEW -p tcp --dport 80 -j ACCEPT

# 3. Install Docker
curl -fsSL https://get.docker.com | sh
sudo usermod -aG docker $USER   # re-login

# 4. Clone repo
git clone https://github.com/sancy1/alexander-portfolio-v2.git
cd alexander-portfolio-v2

# 5. Configure env files
cd deploy/oracle/env-files
for f in *.env.example; do cp "$f" "${f%.example}"; done
# fill in every *.env (secrets, DB URLs, API keys)
cp shared.env.example shared.env   # set OCIR_PREFIX, IMAGE_TAG, GATEWAY_SECRET

# 6. Deploy (builds images on the VM — no registry needed)
docker compose -f ../docker-compose.yml --env-file shared.env up -d --build
```

## With OCIR (recommended for CI/CD)

1. Create an OCIR repository `portfolio` in your tenancy (e.g. `axl1.ocir.io/axl1/portfolio`).
2. Set `OCIR_PREFIX=axl1.ocir.io/axl1/portfolio` in `shared.env`.
3. On the VM: `docker login axl1.ocir.io` (auth token from OCI console).
4. CI (`.github/workflows/deploy-oracle.yml`) builds + pushes images tagged with
   the git SHA, then SSHes into the VM and runs `docker compose pull && up -d`.

## GitHub secrets required for CI deploy

| Secret | Purpose |
|--------|---------|
| `OCIR_USERNAME` / `OCIR_AUTH_TOKEN` | OCIR push login |
| `ORACLE_VM_HOST` | VM public IP or DNS |
| `ORACLE_VM_SSH_KEY` | Private key for deploy user |
| `ORACLE_VM_USER` | SSH user (default `ubuntu`) |

## Per-service env files

| File | Service | Port |
|------|---------|------|
| `auth-service.env` | Auth Service (.NET) | 8080 |
| `notification-service.env` | Notification Service (Go) | 8081 |
| `ai-studio.env` | AI Studio (Python/FastAPI) | 5291 |
| `risk-service.env` | Risk Service (.NET) | 5292 |
| `blog-service.env` | Blog Service (.NET) | 5293 |
| `landing-page-service.env` | Landing Page Service (.NET) | 5294 |
| `shared.env` | Registry prefix, image tag, gateway secret | — |

Inter-service URLs inside the compose network use container names
(e.g. `http://blog-service:5293`, `http://risk-service:5292`) — set the
corresponding `*_SERVICE_URL` vars in each env file accordingly.

## Health checks

- Gateway: `http://<vm>/`
- Blog: `http://<vm>:5293/api/v1/health`
- Risk: `http://<vm>:5292/api/v1/health`
- Auth: `http://<vm>:8080/health` (check service docs)

## Moving off Render

Render env vars map 1:1 onto these env files. When cutting over:
1. Fill `env-files/*.env` with production values.
2. `docker compose up -d` on the VM.
3. Update DNS / gateway routes.
4. Render services can be suspended once verified.
