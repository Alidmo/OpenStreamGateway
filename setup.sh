#!/usr/bin/env bash
# =============================================================================
# setup.sh — One-time developer setup
# =============================================================================
set -euo pipefail

echo "▶ Checking prerequisites..."
command -v dotnet >/dev/null 2>&1 || { echo "dotnet SDK not found. Install from https://dotnet.microsoft.com"; exit 1; }
command -v node   >/dev/null 2>&1 || { echo "Node.js not found. Install from https://nodejs.org"; exit 1; }
command -v docker >/dev/null 2>&1 || { echo "Docker not found. Install from https://docker.com"; exit 1; }

echo "▶ Restoring .NET packages..."
dotnet restore OpenStreamGateway.sln

echo "▶ Installing npm packages..."
cd openstream-ui && npm install && cd ..

echo "▶ Making scripts executable..."
chmod +x scripts/*.sh

echo ""
echo "✔ Setup complete!"
echo ""
echo "  make run           — Start API locally (needs Redis on 6379)"
echo "  make run-docker    — Start full Docker Compose stack"
echo "  make test          — Run all backend tests"
echo "  make test-fe       — Run frontend tests"
echo "  make docker-test   — Full Docker integration smoke test"
echo "  make load-test     — NBomber load test (Docker stack must be running)"
