# Resultado do teste de carga (k6) — 2026-11-25 21:38 UTC

Cenário **transactions**, alvo http://gateway:8080, duração 15s (mais 5s de aquecimento), 20 contas, modelo aberto (constant-arrival-rate).

| Operação | Taxa alvo | Total | RPS obtido | Erros | Não disparadas | p50 ms | p95 ms | p99 ms | máx ms | Status HTTP |
|---|---|---|---|---|---|---|---|---|---|---|
| POST /transactions | 20 rps | 300 | 20.0 | 0.00% | 0 | 107.8 | 365.9 | 576.0 | 614.9 | 201:300 |

## Critérios
- POST /transactions: erro 0.00% (limite 5.00%) ✅ · perda total, com não disparadas, 0.00% ✅ · p95 365.9 ms (limite 500 ms) ✅
- Consistência eventual: OK — consolidado igual ao saldo transacional e ao extrato nas 20 contas em 35.8s; 300 lançamentos confirmados (201) = 300 no extrato, sem duplicidade ✅

**Resultado: APROVADO**
