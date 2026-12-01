# 5. Arquitetura de Tecnologia (TOGAF ADM — Fase D)

## 5.1 Stack

| Camada | Tecnologia | Versão | Licença | Decisão |
|---|---|---|---|---|
| Runtime | .NET / ASP.NET Core | 10.0 LTS | MIT | [ADR-0010](../adr/0010-runtime-dotnet-10-lts.md) |
| Persistência | PostgreSQL + EF Core + Npgsql | 17 / 10.0 | PostgreSQL / MIT | [ADR-0011](../adr/0011-postgresql.md) |
| Mensageria | RabbitMQ + RabbitMQ.Client | 4.1 / 7.2 | MPL-2.0 / Apache-2.0 | [ADR-0003](../adr/0003-mensageria-rabbitmq.md) |
| Gateway | YARP | 2.3 | MIT | [ADR-0014](../adr/0014-api-gateway-e-protecao-de-borda.md) |
| Validação | FluentValidation | 12.2 | Apache-2.0 | |
| Resiliência | Polly | 8.9 | BSD-3 | |
| Observabilidade | OpenTelemetry .NET (OTLP) | 1.20 | Apache-2.0 | |
| Documentação de API | Microsoft.AspNetCore.OpenApi + Scalar | 10.0 / 2.18 | MIT | |
| Testes | xUnit v3, Shouldly, NSubstitute, Testcontainers | — | Apache-2.0 / BSD-3 / MIT | [ADR-0007](../adr/0007-bibliotecas-e-licencas.md) |
| Containers | Docker (multi-stage, Alpine, não-root) | — | — | |
| Nuvem | Azure Container Apps, PostgreSQL Flexible Server, Key Vault, Front Door Premium + WAF | — | — | [ADR-0009](../adr/0009-azure-container-apps.md) |
| IaC | Terraform + azurerm | ≥ 1.9 / 5.12 | BUSL (CLI) / MPL-2.0 | |
| Teste de carga | k6 (imagem `grafana/k6`, ferramenta externa) | 2.4 | AGPL-3.0 | [ADR-0016](../adr/0016-teste-de-carga-com-k6.md) |
| Orquestração local | .NET Aspire (AppHost) | 17.0 | MIT | [ADR-0022](../adr/0022-aspire-apphost-para-desenvolvimento-local.md) |
| CI | GitHub Actions + Dependabot | — | — | |

## 5.2 Ambiente local (Docker Compose)

```mermaid
flowchart LR
    subgraph frontend
        WEB[web :8080<br/>nginx não-root]
    end
    subgraph backend
        GW[gateway :8000]
        ID[identity]
        TX[transactions<br/>API]
        CO[consolidation<br/>API]
        PG[(postgres 17<br/>um banco por serviço)]
        TXW[transactions-worker<br/>outbox]
        MQ{{rabbitmq 4.1}}
        COW[consolidation-worker<br/>consumidor]
    end
    WEB --> GW
    GW --> ID & TX & CO
    ID & TX & CO --> PG
    PG --> TXW
    TXW --> MQ
    MQ --> COW
    COW --> PG
```

A seta `PG --> TXW` indica o sentido do dado (o worker lê o outbox); as APIs não têm ligação com o RabbitMQ. O Jaeger (perfil `observability`) recebe OTLP de todos os serviços e foi omitido do diagrama.

- Builds **multi-stage** (SDK só no estágio de build), restore em **modo travado** (lock files), imagem final `aspnet:10.0-alpine` executando como **usuário não-root** (`$APP_UID`) com binários somente-leitura.
- **Healthchecks** em todos os containers; `depends_on: condition: service_healthy` garante ordem de subida: cada worker só sobe depois da API do mesmo serviço (que aplica as migrations) e do RabbitMQ.
- Hardening em runtime: `read_only: true`, `tmpfs /tmp`, `cap_drop: ALL`, `no-new-privileges`, limites de CPU/memória.
- **Segredos via Docker secrets** (arquivos em `/run/secrets`, lidos pelo provedor `KeyPerFile`), gerados por `scripts/generate-secrets.*`, com um conjunto por serviço e por worker. Só os workers recebem a senha do RabbitMQ. Nada sensível no `docker-compose.yml` nem no repositório.
- Redes separadas: `frontend` (web ↔ gateway) e `backend` (serviços, banco, broker). Postgres e RabbitMQ Management expostos só em `127.0.0.1`.

Para o dia a dia de desenvolvimento há um segundo caminho, o AppHost do .NET Aspire, que roda os serviços como processos locais com depuração e dashboard de telemetria. O compose continua sendo o ambiente do CI e do teste de carga, por ser o que reproduz as imagens e restrições de produção ([ADR-0022](../adr/0022-aspire-apphost-para-desenvolvimento-local.md), [guia](../guias/ambiente-local.md)).

## 5.3 Ambiente de nuvem (Azure, Terraform)

```mermaid
flowchart TB
    U[Usuários / Canais] -->|HTTPS| AFD[Azure Front Door Premium<br/>WAF DRS 2.1 · Bot Manager · Rate limit · Geo BR]
    AFD -->|X-Azure-FDID| GWA
    AFD --> WEBA
    subgraph VNET["VNet 10.40.0.0/16 — Brazil South"]
        subgraph ACA["Container Apps Environment (zona redundante)"]
            WEBA[ca-web]
            GWA[ca-gateway]
            IDA[ca-identity<br/>ingress interno]
            TXA[ca-transactions<br/>API · min 2 réplicas]
            COA[ca-consolidation<br/>API · min 2 réplicas]
            TXWA[ca-transactions-worker<br/>sem ingress · réplicas fixas]
            COWA[ca-consolidation-worker<br/>sem ingress · KEDA: fila]
            MQA[ca-rabbitmq<br/>Azure Files]
            JOB[caj-db-bootstrap]
        end
        subgraph DBNET["snet-database (NSG: só apps)"]
            PGA[(PostgreSQL Flexible<br/>HA zona redundante · PITR 35d)]
        end
    end
    KV[Key Vault<br/>RBAC · purge protection]
    LAW[Log Analytics + App Insights]
    ACR[Container Registry]
    GWA --> IDA & TXA & COA
    TXWA --> MQA --> COWA
    ACA -->|Managed Identity| KV
    ACA --> LAW
    ACA -->|AcrPull| ACR
    IDA & TXA & COA & TXWA & COWA --> PGA
```

Código: [`infra/terraform`](../../infra/terraform) — módulos `network`, `observability`, `keyvault`, `postgres`, `container_apps`, `edge` compostos em `modules/platform`; ambientes `environments/dev` e `environments/prod`. Estado remoto em Storage com autenticação Entra ID e lock.

| Aspecto | dev | prod |
|---|---|---|
| Réplicas mínimas por API | 0 (escala a zero) | 2 (zonas distintas) |
| Worker do outbox (`ca-transactions-worker`) | 1 réplica fixa | 2 réplicas fixas |
| Worker do consolidado (`ca-consolidation-worker`) | 1 a 3, KEDA pela fila | 2 a 10, KEDA pela fila |
| PostgreSQL | B1ms, sem HA | GP D2ds_v5, HA zona redundante, geo-backup, PITR 35 d |
| WAF | Detection | Prevention + geo-filtro BR |
| Logs | 30 d, teto 2 GB/dia | 90 d, teto 10 GB/dia |
| Orçamento | US$ 700/mês (a estimativa atual, com os workers, é US$ 741; ver [custos](../finops/estimativa-custos.md)) | US$ 2.600/mês |

Os workers não têm ingress: só o orquestrador os alcança, pelas probes de health. O worker do outbox tem réplicas fixas porque faz polling no banco (nenhum evento o acordaria do zero). O worker do consolidado mantém no mínimo 1 réplica também em dev porque é ele que declara a fila na subida; com zero réplicas em um ambiente novo a fila não existiria e a regra do KEDA nunca dispararia. Consequência: dev não escala totalmente a zero ([ADR-0021](../adr/0021-workers-em-processos-separados.md), [custos](../finops/estimativa-custos.md)).

## 5.4 Escalabilidade e capacidade
- **Stateless:** APIs e workers escalam horizontalmente e de forma independente; nenhum estado em memória além de caches de configuração.
- **Lançamentos:** gargalo natural é a contenção por conta (concorrência otimista). Contas diferentes escalam linearmente. Para contas "quentes" (ex.: conta de liquidação), evolução: *sharding* do saldo ou fila serial por conta.
- **Outbox:** roda no worker de Lançamentos; várias réplicas processam em paralelo (`SKIP LOCKED`); lote de 100 a cada 500 ms ≈ 200 eventos/s por réplica, e lotes cheios são processados sem espera. Escalar o outbox não exige mais réplicas da API.
- **Consolidado:** o worker escala por profundidade de fila (KEDA, alvo de 500 mensagens por réplica) e a API por tráfego HTTP; leituras são consultas indexadas O(dias + lançamentos do dia). Medido localmente com k6 (Docker Desktop, 8 vCPU): **90 req/s com p95 12,8 ms** e 0% de erro.
- **Banco:** pool de conexões por réplica limitado (60), agora contado também por réplica de worker; PgBouncer integrado do Flexible Server habilitável; réplica de leitura para o Consolidado se necessário.

## 5.5 Alta disponibilidade e recuperação de desastres

| Componente | HA | DR |
|---|---|---|
| APIs | ≥ 2 réplicas em zonas distintas; probes | Imagens no ACR; IaC recria a região |
| Workers | 2 réplicas em prod; concorrência segura por `SKIP LOCKED` (outbox) e consumidores concorrentes na fila | Estado fica no banco (outbox) e na fila; um worker novo retoma de onde parou |
| PostgreSQL | Standby síncrono em outra zona (failover automático) | Geo-backup → restauração em região par |
| RabbitMQ | Fase 1: nó único persistente (outbox protege escrita) → alvo cluster 3 nós | Mensagens não confirmadas permanecem no outbox |
| Front Door | Global, gerenciado | — |

**RPO:** 0 para lançamentos confirmados (commit síncrono + HA). **RTO:** ~minutos para falha de zona; < 4 h para falha de região (restauração geo + IaC).
