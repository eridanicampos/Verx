# Resultado do teste de carga (k6) — 2026-11-25 20:41 UTC

Cenário **consolidated**, alvo http://gateway:8080, duração 30s (mais 5s de aquecimento), 20 contas, modelo aberto (constant-arrival-rate).

| Operação | Taxa alvo | Total | RPS obtido | Erros | Não disparadas | p50 ms | p95 ms | p99 ms | máx ms | Status HTTP |
|---|---|---|---|---|---|---|---|---|---|---|
| GET /balance (consolidado) | 50 rps | 1501 | 50.0 | 0.00% | 0 | 6.0 | 12.0 | 19.7 | 76.8 | 200:1501 |

## Critérios
- GET /balance (consolidado): erro 0.00% (limite 5.00%) ✅ · perda total, com não disparadas, 0.00% ✅ · p95 12.0 ms (limite 500 ms) ✅
- Consistência eventual: não aplicável (cenário somente leitura) ✅

**Resultado: APROVADO**
