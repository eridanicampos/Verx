#!/usr/bin/env bash
# Executa o teste de carga com a imagem oficial do k6 contra a stack do docker-compose.
# Uso: bash tests/load/run.sh [consolidated|transactions|mixed]   (parâmetros por variável de ambiente; ver README.md)
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && (pwd -W 2>/dev/null || pwd))"
export SCENARIO="${1:-${SCENARIO:-consolidated}}"

K6_IMAGE="${K6_IMAGE:-grafana/k6:2.4.0}"
K6_NETWORK="${K6_NETWORK:-cashflow_frontend}"
RESULTS="${LOADTEST_RESULTS:-$ROOT/loadtest-results}"
PASSWORD_FILE="${LOADTEST_PASSWORD_FILE:-$ROOT/secrets/identity/Identity__SeedUsers__0__Password}"
export BASE_URL="${BASE_URL:-http://gateway:8080}"

mkdir -p "$RESULTS"

# A senha entra no container por variável de ambiente já definida (passada só pelo nome) ou por arquivo montado:
# em nenhum dos casos o valor aparece na linha de comando.
credentials=(-e CASHFLOW_PASSWORD)
if [ -z "${CASHFLOW_PASSWORD:-}" ]; then
  credentials=(-v "$PASSWORD_FILE:/run/secrets/loadtest_password:ro" -e CASHFLOW_PASSWORD_FILE=/run/secrets/loadtest_password)
fi

status=0
MSYS_NO_PATHCONV=1 docker run --rm \
  --network "$K6_NETWORK" \
  --user "$(id -u):$(id -g)" \
  -v "$ROOT/tests/load:/scripts:ro" \
  -v "$RESULTS:/results" \
  "${credentials[@]}" \
  -e OUTPUT_DIR=/results \
  -e BASE_URL -e SCENARIO -e CASHFLOW_USERNAME \
  -e READ_RPS -e WRITE_RPS -e DURATION -e WARMUP -e ACCOUNTS \
  -e MAX_ERROR_RATE -e P95_MS -e MAX_VUS -e CONVERGENCE_TIMEOUT \
  "$K6_IMAGE" run --quiet /scripts/cashflow.js || status=$?

if [ "$status" -ne 0 ]; then
  echo "k6 terminou com código $status (99 = threshold reprovado)." >&2
  exit "$status"
fi

# Os thresholds do k6 não comparam métricas entre si; o veredito completo (perda total e conferência entre o
# que o cliente viu confirmado e o extrato) fica no relatório JSON.
report="$(ls -t "$RESULTS"/loadtest-"$SCENARIO"-*.json | head -n 1)"
if ! grep -q '"approved": true' "$report"; then
  echo "Relatório $report reprovado." >&2
  exit 1
fi
