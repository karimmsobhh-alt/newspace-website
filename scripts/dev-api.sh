#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -f .env.local ]]; then
  set -a
  source .env.local
  set +a
fi
export ASPNETCORE_ENVIRONMENT="${ASPNETCORE_ENVIRONMENT:-Development}"
export ASPNETCORE_URLS="${ASPNETCORE_URLS:-http://0.0.0.0:8080}"
if command -v dotnet >/dev/null; then
  exec dotnet run --project backend/NewSpace.Api.csproj --no-launch-profile
elif [[ -x "$HOME/.dotnet/dotnet" ]]; then
  exec "$HOME/.dotnet/dotnet" run --project backend/NewSpace.Api.csproj --no-launch-profile
else
  echo 'Install .NET SDK 10 before starting the API.' >&2
  exit 1
fi
