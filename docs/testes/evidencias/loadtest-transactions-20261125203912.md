# Resultado do teste de carga (k6) — 2026-11-25 20:39 UTC

Cenário **transactions**, alvo http://gateway:8080, duração 15s (mais 5s de aquecimento), 20 contas, modelo aberto (constant-arrival-rate).

| Operação | Taxa alvo | Total | RPS obtido | Erros | Não disparadas | p50 ms | p95 ms | p99 ms | máx ms | Status HTTP |
|---|---|---|---|---|---|---|---|---|---|---|
| POST /transactions | 20 rps | 301 | 20.1 | 0.00% | 0 | 14.3 | 78.1 | 256.4 | 382.8 | 201:301 |

## Critérios
- POST /transactions: erro 0.00% (limite 5.00%) ✅ · perda total, com não disparadas, 0.00% ✅ · p95 78.1 ms (limite 500 ms) ✅
- Consistência eventual: OK — consolidado igual ao saldo transacional e ao extrato nas 20 contas em 2.1s; 301 lançamentos confirmados (201) = 301 no extrato, sem duplicidade ✅

**Resultado: APROVADO**
