# 4. Arquitetura de Aplicação (TOGAF ADM — Fase C, Aplicação)

## 4.1 Visões C4
- [Nível 1 — Contexto](../c4/c4-contexto.md)
- [Nível 2 — Containers (inclui camada de UI/Cliente)](../c4/c4-containers.md)
- [Nível 3 — Componentes](../c4/c4-componentes.md)
- Modelo formal: [`docs/c4/workspace.dsl`](../c4/workspace.dsl) (Structurizr)

## 4.2 Organização do código

```
src/
├── BuildingBlocks/        # 0 - BuildingBlocks: chassi técnico (ADR-0017)
│   ├── CashFlow.BuildingBlocks.Domain
│   ├── CashFlow.BuildingBlocks.Application
│   ├── CashFlow.BuildingBlocks.Infrastructure
│   └── CashFlow.ServiceDefaults
├── API/                   # 1 - Presentation (Minimal APIs, ADR-0018)
│   ├── CashFlow.Transactions.Api
│   ├── CashFlow.Consolidation.Api
│   ├── CashFlow.Identity.Api      # projeto único com pastas por camada (ADR-0008)
│   └── CashFlow.Gateway           # YARP + rate limiting
├── Workers/               # 1 - Workers (ADR-0021)
│   ├── CashFlow.Transactions.Worker    # OutboxProcessor
│   └── CashFlow.Consolidation.Worker   # consumidor de eventos
├── Application/           # 2 - Application (CQRS)
│   ├── CashFlow.Transactions.Application
│   └── CashFlow.Consolidation.Application
├── Domain/                # 3 - Domain (agregados e Value Objects, ADR-0019)
│   ├── CashFlow.Transactions.Domain
│   └── CashFlow.Consolidation.Domain
├── Infrastructure/        # 4 - Infra
│   ├── CashFlow.Transactions.Infrastructure
│   └── CashFlow.Consolidation.Infrastructure
├── Tests/                 # 5 - Tests
│   ├── CashFlow.Transactions.UnitTests / IntegrationTests
│   ├── CashFlow.Consolidation.UnitTests / IntegrationTests
│   ├── CashFlow.Identity.Tests
│   └── CashFlow.Gateway.Tests
├── Aspire/                # 6 - Aspire
│   └── CashFlow.AppHost           # orquestração do ambiente de desenvolvimento (ADR-0022)
└── Web/cashflow-web/      # Console Web (UI) + Nginx
tests/load/                # teste de carga com k6 (ADR-0016)
docker/                    # Dockerfiles: identity, transactions, transactions-worker,
                           #   consolidation, consolidation-worker, gateway
```

A organização usa uma pasta por camada, e dentro de cada uma um projeto por serviço. As regras de dependência estão no [ADR-0013](../adr/0013-clean-architecture.md):

```mermaid
flowchart TB
    HOST["Hosts: Api e Worker"]
    INF[Infrastructure]
    APP[Application]
    DOM[Domain]
    SD[ServiceDefaults]
    BBI[BuildingBlocks.Infrastructure]
    BBA[BuildingBlocks.Application]
    BBD[BuildingBlocks.Domain]
    HOST --> SD
    HOST --> INF
    INF --> BBI
    INF --> APP
    APP --> BBA
    APP --> DOM
    SD --> BBD
    BBA --> BBD
    DOM --> BBD
```

As APIs e o worker do Consolidado também referenciam a Application diretamente, para registrar handlers e projetores; a seta foi omitida porque o caminho já aparece via Infrastructure.

Os serviços não se referenciam. O que compartilham é o chassi técnico, que não contém nenhum tipo de negócio; os contratos de eventos continuam separados por serviço ([ADR-0004](../adr/0004-contratos-sem-projeto-compartilhado.md), revisado pelo [ADR-0017](../adr/0017-chassi-tecnico-compartilhado.md)).

### Chassi técnico (`src/BuildingBlocks`)

| Projeto | Conteúdo |
|---|---|
| `CashFlow.BuildingBlocks.Domain` | `Entity`, `AggregateRoot`, `IDomainEvent`, `Result`/`Result<T>`, `Error`, `ErrorType`, `ErrorDetail`. Sem dependências externas |
| `CashFlow.BuildingBlocks.Application` | `ICommand`/`ICommandHandler`/`IQuery`/`IQueryHandler`, `ValidationBehavior`, registro de handlers, `MustBeValid`, paginação (`PageRequest`, `PagedResult<T>`, `PageCursor`) |
| `CashFlow.BuildingBlocks.Infrastructure` | `SnakeCaseNamingExtensions`, `RabbitMqConnection` e opções de conexão |
| `CashFlow.ServiceDefaults` | Segredos por arquivo, Kestrel endurecido, observabilidade (log JSON + OpenTelemetry), autenticação JWT e políticas por escopo, rate limiting com `Retry-After`, cabeçalhos de segurança, forwarded headers, `Error → ProblemDetails`, health (`/health/live`, `/health/ready`), OpenAPI + Scalar em `Development`, aplicação de migrations |

### Camadas de um serviço de negócio (Lançamentos)

| Projeto | Pastas |
|---|---|
| `CashFlow.Transactions.Api` | `Endpoints/` (`AccountsEndpoints`, `TransactionsEndpoints`) · `Contracts/` (requests) · `Configuration/` (políticas de autorização e de rate limiting) |
| `CashFlow.Transactions.Worker` | `Program.cs`: compõe persistência + publicação do outbox e expõe só health |
| `CashFlow.Transactions.Application` | `Accounts/Commands/OpenAccount/` · `Accounts/Queries/GetAccountById/` · `Accounts/Services/` · `Transactions/Commands/RegisterTransaction/` · `Transactions/Queries/ListTransactions/` · `Transactions/Services/` · `Contracts/` (respostas) · `IntegrationEvents/` (contratos `V1` e tradução dos eventos de domínio) · `Configuration/` |
| `CashFlow.Transactions.Domain` | `Accounts/` (`Account`, `HolderName`, `Document`, `OverdraftLimit`, `AccountOpened`, erros, repositório) · `Transactions/` (`Transaction`, `TransactionAmount`, `IdempotencyKey`, `TransactionDescription`, `TransactionType`, `TransactionRegistered`, erros, repositório) · `Shared/` (`Money`, `IUnitOfWork`) |
| `CashFlow.Transactions.Infrastructure` | `Context/` · `EntityConfiguration/` · `Repository/` · `UnitOfWork/` · `Migrations/` · `Outbox/` · `Messaging/` · `Security/` · `Health/` · `Configurations/` |

O Consolidado segue a mesma estrutura, com `Balances/`, `Ledger/`, `Accounts/` e `Shared/` no Domain, e `Messages/` (modelo de leitura dos eventos) e `Projections/` no Application.

### Fluxo de uma requisição de escrita

```mermaid
flowchart LR
    EP[Endpoint<br/>HTTP → comando] --> VB[ValidationBehavior<br/>validador delega aos<br/>Value Objects]
    VB --> H[CommandHandler<br/>monta os Value Objects]
    H --> SVC[Serviço de aplicação<br/>idempotência · retentativa]
    SVC --> AGG[Agregado<br/>invariantes · evento de domínio]
    SVC --> OB[Outbox<br/>evento de integração V1]
    SVC --> UOW[(Unit of Work<br/>commit único)]
```

- O **endpoint** não valida: o header `Idempotency-Key` e o campo `type` chegam crus ao comando.
- A **validação** vive nos Value Objects; o validador FluentValidation delega a eles com `MustBeValid`, e o `ValidationBehavior` agrega as falhas em um único erro `validation.failed`.
- O **agregado** garante as invariantes (`Account.Register`: saldo, limite, conta ativa) e levanta o evento de domínio.
- O **serviço de aplicação** traduz o evento de domínio no evento de integração `V1` e o grava no outbox na mesma unidade de trabalho do agregado. A API termina aí; publicar é trabalho do worker.

## 4.3 Catálogo de APIs

| Método | Rota (via Gateway) | Serviço | Escopo | Observações |
|---|---|---|---|---|
| POST | `/auth/token` | Identidade | anônimo | Rate limit estrito; `useCookie` para web |
| POST | `/auth/refresh` | Identidade | refresh token | Rotação + detecção de reuso |
| POST | `/auth/revoke` | Identidade | refresh token | Logout (revoga família) |
| GET | `/.well-known/openid-configuration`, `/.well-known/jwks.json` | Identidade | anônimo | Discovery/JWKS |
| POST | `/api/v1/accounts` | Lançamentos | `transactions:write` | Documento cifrado; resposta mascarada |
| GET | `/api/v1/accounts/{id}` | Lançamentos | `transactions:read` | Saldo transacional (fonte da verdade) |
| POST | `/api/v1/accounts/{id}/transactions` | Lançamentos | `transactions:write` | **`Idempotency-Key` obrigatório**; 201/200 replay/409/422 |
| GET | `/api/v1/accounts/{id}/transactions?from&to&pageSize&cursor` | Lançamentos | `transactions:read` | Extrato paginado por cursor (padrão 50, máx. 200) |
| GET | `/api/v1/accounts/{id}/balance?at=` | Consolidado | `balances:read` | Saldo em qualquer instante |
| GET | `/api/v1/accounts/{id}/daily-balances?from&to&pageSize&cursor` | Consolidado | `balances:read` | Até 366 dias; paginado por cursor (padrão 31, máx. 366) |

As listagens respondem `{ items, pageSize, nextCursor, hasMore }` ([ADR-0020](../adr/0020-paginacao-por-cursor.md)). Os workers não expõem API, só `/health/live` e `/health/ready`.

Erros seguem **RFC 9457 (Problem Details)** com `code` estável:

| HTTP | Quando |
|---|---|
| 400 | Validação: `validation.failed`, com cada regra violada em `errors[] { field, code, message }` (por exemplo `idempotency.key_required`, `transaction.invalid_type`) · paginação: `pagination.invalid_page_size`, `pagination.invalid_cursor` · período: `balance.invalid_range` |
| 401 / 403 | Sem token/inválido · escopo insuficiente |
| 404 | Conta inexistente (`account.not_found`, `balance.account_not_found`) |
| 409 | `idempotency.key_reused`, `account.duplicate_holder`, `transaction.concurrency_conflict` |
| 422 | Regra de negócio (`account.insufficient_funds`, `account.inactive`) |
| 429 | Rate limit (com `Retry-After`) |

Catálogo completo de códigos, exemplos de resposta e as respostas sem `code`: [Contratos](../contratos/README.md#erros).

## 4.4 Padrões aplicados

| Padrão | Onde | Motivo |
|---|---|---|
| Clean Architecture / DIP | Serviços de negócio | Testabilidade, isolamento de tecnologia |
| Aggregate (DDD) | `Account`, `Transaction`, `DailyBalance`, `LedgerEntry` | Invariantes em um único ponto; `Transaction` só nasce por `Account.Register` |
| Value Object | `Money`, `TransactionAmount`, `Document`, `HolderName`, `OverdraftLimit`, `IdempotencyKey`, `TransactionDescription`, `DateRange` | Regra de formato junto do dado; estado inválido não é representável |
| Domain Event → Integration Event | `AccountOpened` → `AccountOpenedV1`; `TransactionRegistered` → `TransactionRegisteredV1` | O domínio não conhece o contrato publicado |
| CQRS (entre serviços) | Lançamentos (escrita) × Consolidado (leitura) | Modelos otimizados para cada carga |
| Transactional Outbox | API de Lançamentos grava; worker publica | Atomicidade banco + evento |
| Idempotent Consumer / Inbox | Worker do Consolidado | At-least-once sem duplicidade |
| Retry com backoff + DLQ | Worker do Consolidado | Falhas transitórias × permanentes |
| Competing Consumers | Workers (`SKIP LOCKED` no outbox; fila no consumidor) | Escala horizontal sem coordenação |
| Idempotency-Key | API de escrita | Retentativas seguras do cliente |
| Optimistic Concurrency | `Account.Version` | Concorrência sem locks longos |
| Result pattern | Domain/Application | Erros de negócio explícitos, sem exceção para o caso esperado |
| Keyset pagination | Extrato e consolidado diário | Custo constante por página; estável sob inserção |
| API Gateway / BFF de borda | YARP | Proteção e roteamento |
| Health Check (liveness × readiness) | Todos os hosts | Orquestrador distingue "morto" de "não pronto" |
| Tolerant Reader | Consumidor | Evolução de contrato sem quebra |
| Service chassis | `BuildingBlocks` + `ServiceDefaults` | Comportamento operacional e de segurança igual em todos os hosts |

## 4.5 Comportamento sob falha (resumo)

| Falha | Efeito | Resultado medido/testado |
|---|---|---|
| RabbitMQ indisponível | A API de Lançamentos não é afetada (não fala com o broker); o outbox acumula e o worker fica *Degraded* | k6: 150 escritas com o broker parado, 0% de erro, convergência total após o retorno · `Api_is_ready_and_registers_transactions_without_broker` |
| Worker do outbox parado | Lançamentos seguem; eventos aguardam na tabela de outbox | `OutboxTests` |
| Worker do Consolidado parado | Lançamentos e leituras do consolidado seguem (defasadas); mensagens aguardam na fila quorum | Fila absorve; KEDA escala ao voltar |
| API do Consolidado indisponível | Projeção continua (worker é outro processo); só as leituras falham | — |
| Banco do Consolidado lento/indisponível | Retry com atraso → DLQ após N tentativas | `RetryAndDeadLetterTests` |
| Mensagem inválida | DLQ imediata (sem retry inútil) | `Poison_message_goes_straight_to_dlq_without_retries` |
| Worker do outbox cai no meio do publish | Mensagem reenviada (at-least-once), Inbox deduplica | `Redelivered_message_is_deduplicated_by_inbox` |
| Pico de acessos/abuso | 429 no gateway/WAF; serviços protegidos | `GatewayTests` |
| Identity indisponível | Tokens já emitidos seguem válidos (validação local via JWKS em cache) | — |

Detalhes e evidências: [`07-qualidade-e-resiliencia.md`](07-qualidade-e-resiliencia.md).
