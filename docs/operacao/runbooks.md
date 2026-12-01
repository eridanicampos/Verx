# Runbooks Operacionais

Desde o [ADR-0021](../adr/0021-workers-em-processos-separados.md) a mensageria roda em dois workers, separados das APIs:

| Worker | Compose | Azure | Faz | `/health/ready` verifica |
|---|---|---|---|---|
| Outbox de Lançamentos | `transactions-worker` | `ca-transactions-worker` | Publica no RabbitMQ os eventos gravados no outbox | `postgres`, `rabbitmq`, `outbox` |
| Consumidor do Consolidado | `consolidation-worker` | `ca-consolidation-worker` | Consome os eventos e projeta o consolidado | `postgres`, `consumer` |

As APIs não falam com o broker: o `/health/ready` delas verifica só o PostgreSQL e **não revela** problema de mensageria. Um worker parado não gera erro em nenhuma requisição; aparece como outbox acumulando ou fila crescendo.

## Mensagens na DLQ
**Sinal:** métrica `cashflow.consumer.deadlettered` > 0 ou fila `consolidation.transactions.dlq` com mensagens.

1. Inspecionar (RabbitMQ Management → Queues → `…dlq` → *Get messages*, ack mode *Nack requeue*): verificar headers `x-death` (motivo), `x-retry-count`, `type` e o payload.
2. Classificar:
   - **Payload inválido / tipo desconhecido** (permanente): corrigir o produtor; a mensagem pode ser descartada após registro no incidente — o lançamento continua íntegro no serviço de Lançamentos.
   - **Falha transitória esgotada** (ex.: banco do Consolidado fora): após normalizar, **reprocessar** movendo da DLQ para a fila principal (*Shovel* do Management: origem `consolidation.transactions.dlq` → destino `consolidation.transactions`). O Inbox garante que reprocessar é seguro.
3. Confirmar convergência comparando `GET /accounts/{id}` (transacional) com `GET /accounts/{id}/balance` (consolidado).

## Consolidado defasado (fila crescendo)
**Sinal:** profundidade de `consolidation.transactions` alta por vários minutos, ou `lastEntryAt` parado nas respostas de `/balance`.
1. Verificar se o worker consumidor está no ar e pronto: `docker compose ps consolidation-worker` (ou as réplicas de `ca-consolidation-worker`) e o `/health/ready` dele (`consumer`).
2. Worker no ar e fila crescendo: é volume. Em Azure o KEDA escala pela fila até o máximo de réplicas; se já estiver no máximo, aumentar `max_replicas`. Conferir também o banco do Consolidado (CPU, conexões).
3. Worker fora do ar: ver os logs do container. As mensagens ficam na fila quorum e são processadas quando ele volta; nada se perde.
4. Fila vazia e consolidado defasado: o problema está antes, no outbox (próximo runbook).

## Outbox acumulando
**Sinal:** health `outbox` do **worker de Lançamentos** em *Degraded* (`pendingOlderThan2Min` ou `parked` > 0). A API de Lançamentos continua saudável e aceitando lançamentos.
1. Verificar se o worker está no ar (`docker compose ps transactions-worker` ou as réplicas de `ca-transactions-worker`) e a conectividade dele com o broker (`/health/ready` do worker → `rabbitmq`). Se o worker não estiver rodando, o health dele não responde: o sinal passa a ser o alerta de mensagens pendentes no banco.
2. Mensagens com `attempts >= MaxAttempts` ficam estacionadas. Após corrigir a causa:
   ```sql
   UPDATE transactions.outbox_messages
      SET attempts = 0, next_attempt_at = now()
    WHERE processed_at IS NULL AND attempts >= 20;
   ```
3. O worker publica automaticamente; duplicatas são descartadas pelo Inbox.

Para consultar o backlog direto no banco:
   ```sql
   SELECT count(*) FILTER (WHERE attempts >= 20) AS estacionadas,
          count(*) AS pendentes,
          min(created_at) AS mais_antiga
     FROM transactions.outbox_messages
    WHERE processed_at IS NULL;
   ```

## Reconstruir o consolidado
O consolidado é derivado; pode ser recalculado a partir dos lançamentos (ex.: após bug de projeção).
1. Parar o worker consumidor — as mensagens aguardam na fila. No compose: `docker compose stop consolidation-worker`. No Azure: desativar a revisão ativa de `ca-consolidation-worker` (`az containerapp revision deactivate`). A API do Consolidado pode continuar no ar, servindo os dados antigos.
2. Truncar `consolidation.ledger_entries`, `daily_balances`, `inbox_messages`.
3. Republicar a partir de `transactions.transactions` (script de backfill que gera `transaction.registered.v1` com `eventId` determinístico = `transactionId`) ou inserir diretamente via SQL entre bancos com `dblink` em janela de manutenção.
4. Religar o worker consumidor (`docker compose start consolidation-worker` ou reativar a revisão) e validar por amostragem.

## Rotação de segredos
| Segredo | Procedimento |
|---|---|
| Senhas de banco/broker | Gerar nova versão no Key Vault → reexecutar `caj-db-bootstrap` (ALTER ROLE) → reiniciar revisão dos apps **e dos workers** (a senha do broker é usada só pelos workers; a do banco, por API e worker de cada serviço) |
| Chave PII (`Pii:EncryptionKeys:kN`) | Adicionar `k2`, definir `Pii:ActiveKeyId=k2`; dados antigos continuam legíveis por `k1`; job de recriptografia opcional; remover `k1` depois |
| Chave JWT | Publicar nova chave no JWKS em paralelo (evolução: múltiplas chaves), trocar a chave de assinatura após o TTL do cache de metadados (padrão 24 h) |
| Local | `./scripts/generate-secrets.sh --force` e `docker compose down -v && docker compose up -d` |

## Conta bloqueada (lockout)
Após 5 senhas erradas a conta fica bloqueada por 15 min (HTTP 423). Desbloqueio manual: `UPDATE identity.users SET lockout_end = NULL, failed_attempts = 0 WHERE username = '…';`
