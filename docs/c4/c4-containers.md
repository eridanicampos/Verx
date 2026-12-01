# C4 — Nível 2: Containers

Inclui a camada de UI/Cliente (Console Web), a borda (Front Door + WAF), o Gateway, as três APIs, os dois workers de mensageria, o broker e os bancos. Fonte formal: [`workspace.dsl`](workspace.dsl) (visões `C2-Containers`, `C2-Mensageria` e `C2-Autenticacao`).

```mermaid
flowchart LR
    operador(["Operador / Analista"])
    canais["Canais Digitais<br/>clientes de API"]

    subgraph cf["CashFlow"]
        web["Console Web<br/><i>Nginx + JavaScript</i>"]
        edge["Front Door + WAF<br/><i>Azure Front Door Premium</i>"]
        gateway["API Gateway<br/><i>ASP.NET Core 10 + YARP</i>"]

        identity["Identidade<br/><i>ASP.NET Core 10</i>"]
        txapi["Lançamentos · API<br/><i>ASP.NET Core 10</i>"]
        txw{{"Lançamentos · Worker<br/><i>OutboxProcessor</i>"}}
        cow{{"Consolidado · Worker<br/><i>consumidor de eventos</i>"}}
        coapi["Consolidado · API<br/><i>ASP.NET Core 10</i>"]

        iddb[("identity db<br/><i>PostgreSQL</i>")]
        txdb[("transactions db<br/><i>PostgreSQL</i>")]
        broker[["Broker<br/><i>RabbitMQ 4.1</i>"]]
        codb[("consolidation db<br/><i>PostgreSQL</i>")]
    end

    operador -->|"HTTPS"| web
    canais -->|"HTTPS + JWT"| edge
    web -->|"API same-origin"| edge
    edge -->|"tráfego inspecionado"| gateway

    gateway -->|"/auth"| identity
    gateway -->|"/api/v1/accounts"| txapi
    gateway -->|"/balance, /daily-balances"| coapi

    identity -->|"lê e grava"| iddb
    txapi -->|"lançamento + outbox<br/>na mesma transação"| txdb
    txw -->|"lê e marca o outbox"| txdb
    txw -->|"publica · AMQP + confirms"| broker
    cow -->|"consome · ack manual"| broker
    cow -->|"inbox + projeção<br/>na mesma transação"| codb
    coapi -->|"lê saldos"| codb

    classDef pessoa fill:#0b5cad,stroke:#083f77,color:#ffffff
    classDef externo fill:#8a8a8a,stroke:#5f5f5f,color:#ffffff
    classDef container fill:#438dd5,stroke:#2e6295,color:#ffffff
    classDef worker fill:#2f6f9f,stroke:#1f4a6b,color:#ffffff
    classDef infra fill:#5a6b7d,stroke:#3d4955,color:#ffffff
    class operador pessoa
    class canais externo
    class web,gateway,identity,txapi,coapi,iddb,txdb,codb,broker container
    class txw,cow worker
    class edge infra
```

Como ler:

- **Toda seta aponta de quem inicia a chamada para quem é chamado.** O worker do Consolidado aponta para o broker porque é ele quem abre a conexão e consome; o dado, nesse trecho, corre no sentido contrário (broker → worker).
- **As APIs não têm seta para o broker.** A API de Lançamentos só grava no próprio banco (lançamento + outbox); quem publica é o worker. A API do Consolidado só lê o banco; quem projeta é o worker ([ADR-0021](../adr/0021-workers-em-processos-separados.md)).
- **Uma relação por par de elementos.** Onde havia duas setas entre os mesmos containers, a descrição foi consolidada em uma.
- **Fora deste diagrama, para não cruzar o fluxo principal:** as APIs de Lançamentos e do Consolidado buscam a chave pública (JWKS) no serviço de Identidade para validar os tokens localmente. Essa relação está no modelo formal, na visão `C2-Autenticacao`.

O diagrama é um `flowchart` em camadas, e não o tipo `C4Container` do Mermaid: este último posiciona os elementos em grade, na ordem em que são declarados, e as setas se sobrepõem.

## Caminho assíncrono (do lançamento ao consolidado)

```mermaid
flowchart LR
    txapi["Lançamentos · API"] -->|"1 · grava lançamento + evento<br/>na mesma transação"| txdb[("transactions db<br/>tabela outbox")]
    txdb -->|"2 · worker lê o lote<br/>FOR UPDATE SKIP LOCKED"| txw{{"Lançamentos · Worker"}}
    txw -->|"3 · publica<br/>com confirms"| broker[["RabbitMQ<br/>fila quorum · retry · DLQ"]]
    broker -->|"4 · entrega<br/>ack manual"| cow{{"Consolidado · Worker"}}
    cow -->|"5 · inbox + projeção<br/>na mesma transação"| codb[("consolidation db")]
    codb -->|"6 · leitura"| coapi["Consolidado · API"]
```

Este segundo diagrama mostra o **sentido do dado**, passo a passo, e por isso algumas setas estão invertidas em relação ao anterior.

## Responsabilidades e decisões por container

| Container | Tecnologia | Escala | Dados que possui | Decisões |
|---|---|---|---|---|
| Console Web | Nginx (imagem não-root) + JS sem framework | Horizontal, estático | Nenhum | CSP restritiva; token em memória; Idempotency-Key gerada no cliente |
| Front Door + WAF | Azure Front Door Premium | Gerenciado | — | [ADR-0014](../adr/0014-api-gateway-e-protecao-de-borda.md) |
| API Gateway | YARP | Horizontal, stateless | — | [ADR-0014](../adr/0014-api-gateway-e-protecao-de-borda.md) |
| Identidade | ASP.NET Core, Minimal APIs | Horizontal | Usuários, refresh tokens | [ADR-0005](../adr/0005-autenticacao-jwt-rs256-e-refresh-token.md), [ADR-0008](../adr/0008-servico-de-identidade-proprio.md) |
| Lançamentos · API | ASP.NET Core, Minimal APIs, Clean Architecture | Horizontal, por tráfego HTTP (concorrência otimista) | Contas, lançamentos, outbox | [ADR-0002](../adr/0002-microsservicos-lancamentos-e-consolidado.md), [ADR-0018](../adr/0018-minimal-apis-em-todos-os-servicos.md), [ADR-0019](../adr/0019-ddd-tatico.md) |
| Lançamentos · Worker | Host ASP.NET Core só com health | Réplicas fixas (`SKIP LOCKED` evita trabalho duplicado) | Nenhum próprio: usa o banco de Lançamentos | [ADR-0012](../adr/0012-transactional-outbox-e-inbox.md), [ADR-0021](../adr/0021-workers-em-processos-separados.md) |
| Broker | RabbitMQ (quorum queues) | Cluster de 3 nós (alvo prod) | Mensagens em trânsito | [ADR-0003](../adr/0003-mensageria-rabbitmq.md) |
| Consolidado · Worker | Host ASP.NET Core só com health | Horizontal, KEDA por profundidade de fila (mínimo 1) | Nenhum próprio: usa o banco do Consolidado | [ADR-0006](../adr/0006-consistencia-eventual-e-projecao-comutativa.md), [ADR-0012](../adr/0012-transactional-outbox-e-inbox.md), [ADR-0021](../adr/0021-workers-em-processos-separados.md) |
| Consolidado · API | ASP.NET Core, Minimal APIs, Clean Architecture | Horizontal, por tráfego HTTP | Inbox, ledger projetado, diários (somente leitura pela API) | [ADR-0006](../adr/0006-consistencia-eventual-e-projecao-comutativa.md), [ADR-0020](../adr/0020-paginacao-por-cursor.md) |
| PostgreSQL | Flexible Server (HA zona redundante) | Vertical + réplicas de leitura | Database-per-service | [ADR-0011](../adr/0011-postgresql.md) |
