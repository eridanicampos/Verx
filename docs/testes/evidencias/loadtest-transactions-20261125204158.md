# Resultado do teste de carga (k6) — 2026-11-25 20:41 UTC

Cenário **transactions**, alvo http://gateway:8080, duração 15s (mais 0s de aquecimento), 5 contas, modelo aberto (constant-arrival-rate).

| Operação | Taxa alvo | Total | RPS obtido | Erros | Não disparadas | p50 ms | p95 ms | p99 ms | máx ms | Status HTTP |
|---|---|---|---|---|---|---|---|---|---|---|
| POST /transactions | 10 rps | 150 | 10.0 | 0.00% | 0 | 8.9 | 16.5 | 22.9 | 27.5 | 201:150 |

## Critérios
- POST /transactions: erro 0.00% (limite 5.00%) ✅ · perda total, com não disparadas, 0.00% ✅ · p95 16.5 ms (limite 500 ms) ✅
- Consistência eventual: OK — consolidado igual ao saldo transacional e ao extrato nas 5 contas em 27.2s; 150 lançamentos confirmados (201) = 150 no extrato, sem duplicidade ✅

**Resultado: APROVADO**
