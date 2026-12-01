# C4 — Nível 3: Componentes (Lançamentos e Consolidado)

Os dois serviços de negócio seguem a Clean Architecture com CQRS, Repository e Unit of Work ([ADR-0013](../adr/0013-clean-architecture.md)). As dependências apontam para dentro: o Domain define agregados, Value Objects e as interfaces de repositório e de Unit of Work; a Application orquestra os casos de uso; a Infrastructure implementa as interfaces. Cada serviço tem dois hosts que compõem as mesmas camadas: a **API** (Minimal APIs, [ADR-0018](../adr/0018-minimal-apis-em-todos-os-servicos.md)) e o **Worker** de mensageria ([ADR-0021](../adr/0021-workers-em-processos-separados.md)).

Em todos os hosts, autenticação JWT, rate limiting, ProblemDetails, health (`/health/live`, `/health/ready`), observabilidade e leitura de segredos vêm do chassi `CashFlow.ServiceDefaults` ([ADR-0017](../adr/0017-chassi-tecnico-compartilhado.md)) e não aparecem nos diagramas.

## Serviço de Lançamentos

```mermaid
flowchart LR
    subgraph Api["Transactions.Api (host HTTP)"]
        EP["Endpoints<br/>AccountsEndpoints · TransactionsEndpoints"]
    end
    subgraph App["Transactions.Application"]
        VB["ValidationBehavior<br/>validadores delegam aos Value Objects"]
        H["Handlers de comando e de consulta<br/>OpenAccount · RegisterTransaction<br/>GetAccountById · ListTransactions"]
        SVC["AccountService · TransactionService<br/>idempotência · retry de concorrência"]
        IE["Eventos de integração V1<br/>tradução dos eventos de domínio"]
    end
    subgraph Dom["Transactions.Domain"]
        AGG["Account → Transaction<br/>agregados · invariante de saldo<br/>eventos de domínio"]
        VO["Value Objects<br/>Money · TransactionAmount · Document<br/>HolderName · OverdraftLimit · IdempotencyKey"]
        PORTS[["Repositórios · IUnitOfWork"]]
    end
    subgraph Infra["Transactions.Infrastructure"]
        PII["AesGcmPiiProtector"]
        OB["EfOutbox"]
        EF[("TransactionsDbContext<br/>Repository · UnitOfWork")]
        OP["OutboxProcessor<br/>FOR UPDATE SKIP LOCKED"]
        PUB["RabbitMqPublisher<br/>publisher confirms"]
    end
    subgraph Wrk["Transactions.Worker (host)"]
        WH["Program<br/>só health"]
    end
    MQ{{"RabbitMQ"}}

    EP --> VB --> H --> SVC
    SVC --> AGG --> VO
    SVC --> IE --> OB --> EF
    SVC --> PORTS -.->|implementado por| EF
    SVC --> PII
    WH --> OP --> PUB --> MQ
    OP --> EF
```

- O **endpoint** só traduz HTTP em comando ou consulta e `Result` em resposta. Consultas não passam pelo `ValidationBehavior`.
- O **handler** monta os Value Objects e chama o serviço de aplicação com tipos de domínio.
- `Account.Register` cria a `Transaction`, garante a invariante de saldo e levanta `TransactionRegistered`; o serviço traduz para `TransactionRegisteredV1` e grava no outbox na mesma unidade de trabalho.
- O **worker** hospeda o `OutboxProcessor`. É o único caminho até o RabbitMQ: a API não registra publicador nem conexão com o broker.

## Serviço de Consolidado

```mermaid
flowchart LR
    MQ{{"RabbitMQ"}}
    subgraph Wrk["Consolidation.Worker (host)"]
        WH["Program<br/>só health"]
    end
    subgraph Api["Consolidation.Api (host HTTP)"]
        EP["BalancesEndpoints<br/>GET /balance?at= · GET /daily-balances"]
    end
    subgraph Infra["Consolidation.Infrastructure"]
        CON["TransactionEventsConsumer<br/>ack manual · prefetch"]
        FP["FailurePolicy<br/>retry × DLQ"]
        UOW[("UnitOfWork · ConsolidationDbContext<br/>Inbox · LedgerEntry · DailyBalance<br/>INSERT … ON CONFLICT")]
    end
    subgraph App["Consolidation.Application"]
        DISP["MessageDispatcher<br/>tolerant reader"]
        PROJ["Projetores<br/>TransactionRegistered · AccountOpened"]
        QH["Handlers de consulta<br/>GetBalanceAt · GetDailyBalances"]
        BSVC["BalanceService<br/>saldo no instante · diário paginado"]
    end
    subgraph Dom["Consolidation.Domain"]
        LE["LedgerEntry · ConsolidatedAccount<br/>validação da mensagem"]
        BAL["DailyBalance · DateRange<br/>BusinessCalendar (UTC)"]
    end

    WH --> CON
    CON -->|consome| MQ
    CON --> FP
    CON --> DISP --> PROJ --> LE
    PROJ --> UOW
    EP --> QH --> BSVC --> BAL
    BSVC --> UOW
```

- O **worker** hospeda o `TransactionEventsConsumer`. O projetor valida a mensagem pelo domínio (`LedgerEntry.Create`); falha de validação vira `PermanentMessageException` e a mensagem vai direto para a DLQ.
- A **API** só lê: não registra consumidor nem conexão com o broker, e continua respondendo com o broker ou o worker fora do ar (com dados defasados).
- API e worker compartilham Application, Domain e Infrastructure, mas cada host registra só o que usa: a API resolve os handlers de consulta e não os projetores; o worker, o contrário (`CompositionTests`).
