# Usando a API

Exemplos de chamadas de ponta a ponta. Para subir o ambiente, veja [Ambiente local](ambiente-local.md); a referência completa de rotas, erros e paginação está em [Contratos](../contratos/README.md).

Use a URL do Gateway conforme o modo: **`http://localhost:8000`** no Docker Compose e **`http://localhost:5000`** no Aspire ou na depuração pela IDE.

A senha do usuário `operador` fica em `secrets/identity/Identity__SeedUsers__0__Password` (compose e depuração pela IDE). No Aspire, ela está no parâmetro `operador-password` do dashboard.

## PowerShell (Windows)

```powershell
$BASE = 'http://localhost:8000'   # ou http://localhost:5000
$PASS = Get-Content secrets\identity\Identity__SeedUsers__0__Password -Raw
$TOKEN = (Invoke-RestMethod -Method Post "$BASE/auth/token" -ContentType 'application/json' `
  -Body (@{ username = 'operador'; password = $PASS } | ConvertTo-Json)).accessToken
$H = @{ Authorization = "Bearer $TOKEN" }

# Abrir conta
$ACCOUNT = (Invoke-RestMethod -Method Post "$BASE/api/v1/accounts" -Headers $H -ContentType 'application/json' `
  -Body '{"holderName":"Maria Silva","holderDocument":"123.456.789-09","overdraftLimit":100}').id

# Crédito e débito (repetir com a mesma Idempotency-Key não duplica)
Invoke-RestMethod -Method Post "$BASE/api/v1/accounts/$ACCOUNT/transactions" -ContentType 'application/json' `
  -Headers ($H + @{ 'Idempotency-Key' = 'deposito-0001' }) -Body '{"type":"credit","amount":250.50,"description":"Depósito"}'
Invoke-RestMethod -Method Post "$BASE/api/v1/accounts/$ACCOUNT/transactions" -ContentType 'application/json' `
  -Headers ($H + @{ 'Idempotency-Key' = 'saque-0001' }) -Body '{"type":"debit","amount":50}'

# Saldo transacional e posição consolidada
Invoke-RestMethod "$BASE/api/v1/accounts/$ACCOUNT" -Headers $H
Invoke-RestMethod "$BASE/api/v1/accounts/$ACCOUNT/balance" -Headers $H

# Extrato, uma página por vez
$page = Invoke-RestMethod "$BASE/api/v1/accounts/$ACCOUNT/transactions?pageSize=1" -Headers $H
$page.items
if ($page.hasMore) {
  $cursor = [uri]::EscapeDataString($page.nextCursor)
  (Invoke-RestMethod "$BASE/api/v1/accounts/$ACCOUNT/transactions?pageSize=1&cursor=$cursor" -Headers $H).items
}
```

## bash (Linux/macOS/WSL, requer `jq`)

```bash
BASE=http://localhost:8000
PASS=$(cat secrets/identity/Identity__SeedUsers__0__Password)
TOKEN=$(curl -s -X POST $BASE/auth/token -H 'Content-Type: application/json' \
  -d "{\"username\":\"operador\",\"password\":\"$PASS\"}" | jq -r .accessToken)

# Abrir conta
ACCOUNT=$(curl -s -X POST $BASE/api/v1/accounts -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"holderName":"Maria Silva","holderDocument":"123.456.789-09","overdraftLimit":100}' | jq -r .id)

# Crédito (repetir com a mesma Idempotency-Key não duplica)
curl -s -X POST $BASE/api/v1/accounts/$ACCOUNT/transactions -H "Authorization: Bearer $TOKEN" \
  -H 'Content-Type: application/json' -H 'Idempotency-Key: deposito-0001' \
  -d '{"type":"credit","amount":250.50,"description":"Depósito"}'

# Débito
curl -s -X POST $BASE/api/v1/accounts/$ACCOUNT/transactions -H "Authorization: Bearer $TOKEN" \
  -H 'Content-Type: application/json' -H 'Idempotency-Key: saque-0001' \
  -d '{"type":"debit","amount":50}'

# Saldo transacional (fonte da verdade) e posição consolidada (agora ou em um instante)
curl -s $BASE/api/v1/accounts/$ACCOUNT -H "Authorization: Bearer $TOKEN"
curl -s "$BASE/api/v1/accounts/$ACCOUNT/balance" -H "Authorization: Bearer $TOKEN"
curl -s "$BASE/api/v1/accounts/$ACCOUNT/balance?at=2026-10-29T15:00:00Z" -H "Authorization: Bearer $TOKEN"

# Consolidado diário do período (paginado: padrão de 31 dias por página)
curl -s "$BASE/api/v1/accounts/$ACCOUNT/daily-balances?from=2026-10-01&to=2026-10-31" -H "Authorization: Bearer $TOKEN"

# Extrato, percorrendo todas as páginas pelo cursor
CURSOR=""
while :; do
  PAGE=$(curl -s -G "$BASE/api/v1/accounts/$ACCOUNT/transactions" -H "Authorization: Bearer $TOKEN" \
    --data-urlencode "pageSize=50" ${CURSOR:+--data-urlencode "cursor=$CURSOR"})
  echo "$PAGE" | jq -c '.items[]'
  [ "$(echo "$PAGE" | jq -r .hasMore)" = "true" ] || break
  CURSOR=$(echo "$PAGE" | jq -r .nextCursor)
done
```

## O que observar

- **Idempotência.** O primeiro `POST` de lançamento responde `201`; repetir com a mesma `Idempotency-Key` e o mesmo corpo responde `200` com o header `Idempotency-Replayed: true`; a mesma chave com corpo diferente responde `409`.
- **Consistência eventual.** O saldo de `GET /accounts/{id}` (Lançamentos) é imediato. O de `GET /accounts/{id}/balance` (Consolidado) chega depois que o worker do outbox publica o evento e o worker do consolidado o projeta; a resposta traz `lastEntryAt` e `consistency: "eventual"`.
- **Paginação.** As listagens devolvem `{ items, pageSize, nextCursor, hasMore }`. O cursor é opaco: reenvie como veio.
- **Erros.** Erros de negócio e de validação vêm como ProblemDetails com `code`. Em erro de validação o `code` é `validation.failed` e cada regra violada vem em `errors[]`. Detalhes em [Contratos](../contratos/README.md#erros).
