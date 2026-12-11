#!/usr/bin/env bash
set -euo pipefail

if [[ $# -ne 1 || $1 != --demo ]]; then
    echo 'Usage: bash scripts/dev.sh --demo' >&2
    exit 2
fi

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
project=InventoryReservation.Web/InventoryReservation.Web.csproj
expected='Host=postgres;Port=5432;Database=stockroom_demo;Username=stockroom_local;Password=stockroom-local-only'
if [[ ${ConnectionStrings__Stockroom:-} != "$expected" ]]; then
    echo 'Demo configuration failed: use the local stockroom_demo connection from the Dev Container.' >&2
    exit 1
fi

export ASPNETCORE_ENVIRONMENT=Development
export DOTNET_ENVIRONMENT=Development

step() {
    local label=$1
    shift
    printf '%s\n' "$label"
    if ! "$@"; then
        printf 'Failed: %s\n' "$label" >&2
        exit 1
    fi
}

wait_for_postgres() {
    local deadline=$((SECONDS + 25))
    while (( SECONDS < deadline )); do
        if timeout 1 bash -c ': > /dev/tcp/postgres/5432' 2>/dev/null; then
            return 0
        fi
        sleep 1
    done
    echo 'PostgreSQL is unreachable. Start the postgres service and retry.' >&2
    return 1
}

step 'Wait for local PostgreSQL' wait_for_postgres
step 'Restore local .NET tools' dotnet tool restore
step 'Restore web dependencies' dotnet restore "$project"
step 'Apply demo database migrations' dotnet ef database update --project "$project"
step 'Seed fictional demo data' dotnet run --project "$project" --no-build --no-launch-profile -- --setup-demo

echo 'Open http://localhost:5080 and use the fictional account in docs/DEVELOPMENT.md.'
if ! dotnet run --project "$project" --no-build --no-launch-profile -- --urls http://0.0.0.0:5080; then
    echo 'Failed: Start the stockroom demo' >&2
    exit 1
fi
