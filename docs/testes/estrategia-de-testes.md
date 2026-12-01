# Estratégia de Testes

## Pirâmide

| Nível | Projeto | O que cobre | Infra |
|---|---|---|---|
| Unitário | `CashFlow.Transactions.UnitTests` | **Domínio:** agregados `Account` e `Transaction` e cada Value Object (`Money`, `TransactionAmount`, `OverdraftLimit`, `HolderName`, `Document`, `IdempotencyKey`, `TransactionDescription`, `TransactionType`). **Aplicação:** validadores, handlers e serviços com as dependências substituídas por dublês (idempotência, retry de concorrência, corrida, paginação do extrato), tradução de eventos de domínio para o outbox. **Chassi:** `ValidationBehavior`, `PageCursor`, `PageRequest`, `PagedResult`. **Infra:** criptografia AES-GCM (rotação, adulteração), backoff do outbox | Nenhuma |
| Unitário | `CashFlow.Consolidation.UnitTests` | **Domínio:** `LedgerEntry`, `DateRange`, saldos, direção e moeda. **Aplicação:** projetores (Inbox, chave natural, payload inválido), despacho de mensagens, saldo em T, consolidado diário paginado. **Infra:** política de falha (retry × DLQ) | Nenhuma |
| Contrato | `ProducerContractTests` / `ConsumerContractTests` | Eventos `*.v1` contra `docs/contratos/exemplos` | Nenhuma |
| Integração | `CashFlow.Transactions.IntegrationTests` | API e worker reais + PostgreSQL + RabbitMQ: **autorização** (401/403/expirado/audiência/chave), **idempotência** (replay, 409, rajada concorrente), invariante de saldo sob concorrência, PII cifrada, **formato de erro** (ProblemDetails com `code` e `errors`), **paginação do extrato** por cursor, **outbox** (atomicidade, broker fora, relays concorrentes), publisher confirms, mensagem sem rota. **Separação de hosts:** a API não registra broker nem relay e fica pronta sem o RabbitMQ (`ApiHostTests`); o worker hospeda o relay, expõe só health e fica *Degraded* sem broker ou com backlog (`WorkerHostTests`) | Testcontainers |
| Integração | `CashFlow.Consolidation.IntegrationTests` | Broker → worker consumidor → projeção → API; **duplicatas (Inbox)**, **DLQ** (poison, inválida, tipo desconhecido, sem MessageId), **retry transitório até DLQ** com contagem, recuperação dentro do orçamento, saldo em instantes, **paginação do consolidado diário** por cursor, eventos fora de ordem, 100 projeções concorrentes, autorização. **Separação de hosts:** a API responde sem broker e não registra consumidor (`ApiHostTests`); o worker hospeda o consumidor e expõe só health (`WorkerHostTests`) | Testcontainers |
| Integração | `CashFlow.Identity.Tests` | Login, JWKS, escopos, anti-enumeração, lockout, rotação e **reuso de refresh token**, revogação, cookie endurecido, rate limit | Testcontainers |
| Componente | `CashFlow.Gateway.Tests` | Roteamento, rate limiting (429 + Retry-After), limite de auth, payload, bypass do Front Door, health | Kestrel in-process |
| Carga | [`tests/load`](../../tests/load/README.md) (k6) | 50 req/s no consolidado (≤ 5% perda), escrita concorrente, consistência entre Lançamentos e Consolidado | Stack completa (Docker Compose) |

**Total: 365 testes automatizados** (contagem de `dotnet test --solution CashFlow.slnx --list-tests` em 25/11/2026):

| Projeto | Testes |
|---|---:|
| `CashFlow.Transactions.UnitTests` | 182 |
| `CashFlow.Consolidation.UnitTests` | 77 |
| `CashFlow.Transactions.IntegrationTests` | 48 |
| `CashFlow.Consolidation.IntegrationTests` | 30 |
| `CashFlow.Identity.Tests` | 17 |
| `CashFlow.Gateway.Tests` | 11 |

Dos 365, 259 são unitários e rodam sem infraestrutura. A cobertura de linhas é gerada no CI (coverlet, formato Cobertura) e publicada como artefato; os percentuais da versão anterior deste documento não foram refeitos depois da refatoração e por isso não são repetidos aqui.

## Como executar

```bash
# Unitários + contrato + integração (requer Docker para Testcontainers)
dotnet test --solution CashFlow.slnx

# Sem Docker: apontar para instâncias existentes
export CASHFLOW_TEST_POSTGRES="Host=localhost;Username=postgres;Password=..."
export CASHFLOW_TEST_RABBITMQ="amqp://user:pass@localhost:5672"
dotnet test --solution CashFlow.slnx

# Cobertura (Cobertura XML)
dotnet test --solution CashFlow.slnx --coverlet --coverlet-output-format cobertura
```

## Resultados de carga

Teste de carga com **k6** em modelo aberto (taxa de chegada constante), descrito em [`tests/load/README.md`](../../tests/load/README.md); decisão em [ADR-0016](../adr/0016-teste-de-carga-com-k6.md).

Ambiente das medições (25/11/2026): stack completa do `docker-compose.yml` (APIs, workers, PostgreSQL e RabbitMQ em containers, com os limites de CPU e memória do compose) no Docker Desktop para Windows, 8 vCPU e 7,6 GiB para o Docker; k6 2.4.0 em container na rede do compose, através do Gateway (com rate limiting ativo). Relatórios brutos, em Markdown e JSON, em [`evidencias/`](evidencias).

| Cenário | Taxa alvo | Total | RPS obtido | Erros | Não disparadas | p50 | p95 | p99 | Consistência | Evidência |
|---|---|---|---|---|---|---|---|---|---|---|
| Misto — leitura do consolidado (60 s) | 50 rps | 3.001 | 50,0 | **0%** | 0 | 6,7 ms | 15,1 ms | 23,8 ms | ✅ | [mixed](evidencias/loadtest-mixed-20261125203946.md) |
| Misto — escrita de lançamentos (60 s) | 20 rps | 1.201 | 20,0 | **0%** | 0 | 9,6 ms | 97,0 ms | 178,4 ms | 20 contas convergiram em 1,4 s; 1.201 confirmados = 1.201 no extrato | [mixed](evidencias/loadtest-mixed-20261125203946.md) |
| Consolidado (30 s) | 50 rps | 1.501 | 50,0 | **0%** | 0 | 6,0 ms | 12,0 ms | 19,7 ms | — | [consolidated](evidencias/loadtest-consolidated-20261125204105.md) |
| Consolidado, folga acima do requisito (30 s) | 90 rps | 2.701 | 90,0 | **0%** | 0 | 5,9 ms | 12,8 ms | 35,8 ms | — | [consolidated](evidencias/loadtest-consolidated-20261125205225.md) |
| Escrita (15 s) | 20 rps | 301 | 20,1 | **0%** | 0 | 14,3 ms | 78,1 ms | 256,4 ms | 20 contas convergiram em 2,1 s; 301 = 301 | [transactions](evidencias/loadtest-transactions-20261125203912.md) |
| Escrita com **RabbitMQ parado** antes do teste e religado 25 s depois (15 s, 5 contas) | 10 rps | 150 | 10,0 | **0%** | 0 | 8,9 ms | 16,5 ms | 22,9 ms | 5 contas convergiram 27,2 s após o fim da carga; 150 = 150 | [transactions](evidencias/loadtest-transactions-20261125204158.md) |

Critérios aplicados em todas as execuções: erro e perda de no máximo 5%, p95 de no máximo 500 ms e consistência fechada em até 30 s (90 s no cenário com o broker parado). O total pode passar em uma unidade o produto taxa × duração, conforme o executor dispare ou não no instante final do intervalo.

**Sensibilidade ao disco.** A escrita e a convergência dependem do `fsync` (commit do PostgreSQL e confirmação das quorum queues do RabbitMQ). Em uma repetição na mesma máquina com o disco do host 99% ocupado, o `pg_test_fsync` no volume do PostgreSQL mediu cerca de 30 `fdatasync`/s (34 ms cada): a leitura do consolidado não mudou (50 rps, 0% de erro, p95 de 13,6 ms), a escrita a 20 rps continuou sem erro mas com p50 de ~100 ms e p95 de 428 ms, e a publicação do outbox ficou abaixo da taxa de entrada, de modo que o consolidado não convergiu em 30 s e o cenário misto foi **reprovado** nesse critério. Com tolerância maior, a convergência fechou em 35,8 s, sem perda nem duplicidade ([relatório](evidencias/loadtest-transactions-20261125213815.md)). O requisito de 50 req/s no consolidado não é afetado; o prazo de convergência é que pede disco com `fsync` rápido.

O Gateway limita 100 req/s por IP (rajada de 200) e todo o tráfego do k6 sai de um único IP; por isso a folga foi medida a 90 rps. Acima do limite o teste passaria a medir o limitador (respostas 429), não a capacidade do serviço.

No CI (`containers-e2e`) o cenário misto roda contra a stack Docker Compose por 60 s com os mesmos critérios, seguido do cenário de resiliência com o broker parado; os relatórios são publicados como artefato (`loadtest-results`).

```bash
READ_RPS=50 WRITE_RPS=20 DURATION=60 MAX_ERROR_RATE=0.05 P95_MS=500 bash tests/load/run.sh mixed
```
