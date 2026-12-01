# CashFlow — Lançamentos e Posição Consolidada

Solução para um banco digital registrar movimentações financeiras (créditos e débitos) e fornecer a **posição consolidada de saldo de cada cliente em qualquer instante**, operando de forma confiável sob alta demanda e falhas parciais.

[![CI](../../actions/workflows/ci.yml/badge.svg)](../../actions/workflows/ci.yml)

Este README é a porta de entrada. O detalhe de cada assunto está em [`docs/`](docs/README.md); o [índice](#documentação) abaixo leva direto a cada documento.

## Visão geral

```mermaid
flowchart LR
    UI[Console Web] --> GW[API Gateway<br/>YARP · rate limiting]
    CH[Canais / APIs] --> GW
    GW --> ID[Identidade<br/>JWT RS256]
    GW --> TX[Lançamentos · API<br/>fonte da verdade]
    GW --> CO[Consolidado · API<br/>saldo em T · diário]
    ID --> DB3[(identity)]
    TX --> DB1[(transactions<br/>+ outbox)]
    DB1 --> TXW[Lançamentos · worker<br/>publica o outbox]
    TXW --> MQ{{RabbitMQ<br/>quorum · retry · DLQ}}
    MQ --> COW[Consolidado · worker<br/>inbox idempotente]
    COW --> DB2[(consolidation)]
    CO --> DB2
```

Três serviços .NET 10 (Identidade, Lançamentos e Consolidado) atrás de um Gateway YARP, cada um com o seu banco PostgreSQL. Lançamentos é a fonte da verdade e grava cada evento no outbox, na mesma transação do lançamento; um worker publica no RabbitMQ e outro worker projeta o consolidado de forma idempotente. As APIs não conhecem o broker: se ele ou o Consolidado caírem, os lançamentos continuam sendo aceitos.

| Requisito | Como foi atendido | Onde ler |
|---|---|---|
| Registrar créditos e débitos com consistência | Agregado `Account` com concorrência otimista; lançamentos imutáveis; `Idempotency-Key` obrigatório | [Negócio](docs/arquitetura/02-arquitetura-de-negocio.md) · [ADR-0019](docs/adr/0019-ddd-tatico.md) |
| Saldo consolidado em um instante | Consolidados diários anteriores + lançamentos do dia até T | [ADR-0006](docs/adr/0006-consistencia-eventual-e-projecao-comutativa.md) |
| Operar com falhas parciais | Transactional Outbox + Inbox, retry com atraso e DLQ, workers separados das APIs | [ADR-0012](docs/adr/0012-transactional-outbox-e-inbox.md) · [ADR-0021](docs/adr/0021-workers-em-processos-separados.md) |
| Alta demanda (50 req/s no consolidado, até 5% de perda) | Serviços stateless, escala por fila (KEDA); medido com k6: 0% de erro | [Testes](docs/testes/estrategia-de-testes.md#resultados-de-carga) |
| Proteção de dados sensíveis | CPF/CNPJ com AES-256-GCM + blind index; eventos sem PII; segredos fora do código; WAF + rate limiting | [Segurança](docs/arquitetura/06-seguranca.md) |

## Como rodar

Pré-requisitos: Docker e, para o Aspire e os testes, o SDK do .NET 10. Instalação, depuração pela IDE e problemas comuns estão no guia de [ambiente local](docs/guias/ambiente-local.md).

**Docker Compose** — a stack como ela é implantada (é o caminho do CI):

```bash
./scripts/generate-secrets.sh                 # Windows: powershell -ExecutionPolicy Bypass -File .\scripts\generate-secrets.ps1
docker compose up -d --build --wait
```

Console Web em http://localhost:8080 e API (Gateway) em http://localhost:8000.

**.NET Aspire** — para programar e depurar, com dashboard de logs e traces:

```bash
dotnet run --project src/Aspire/CashFlow.AppHost
```

Gateway em http://localhost:5000 e dashboard em http://localhost:15200. Detalhes em [`src/Aspire/README.md`](src/Aspire/README.md).

**Testes:**

```bash
dotnet build CashFlow.slnx                    # 0 erros, 0 warnings (TreatWarningsAsErrors)
dotnet test --solution CashFlow.slnx          # unitários, contrato e integração (Testcontainers; requer Docker)
bash tests/load/run.sh mixed                  # teste de carga com k6, com a stack do compose no ar
```

Exemplos de chamadas (token, abrir conta, lançar, consultar saldo, paginar o extrato): [Usando a API](docs/guias/usando-a-api.md).

## Documentação

### Para começar
| Documento | Conteúdo |
|---|---|
| [Ambiente local](docs/guias/ambiente-local.md) | Pré-requisitos, segredos, Docker Compose, Aspire, depuração pela IDE, problemas comuns |
| [Usando a API](docs/guias/usando-a-api.md) | Exemplos de ponta a ponta em PowerShell e bash |
| [Orquestração com Aspire](src/Aspire/README.md) | O que o AppHost sobe, segredos gerados, Aspire × compose |

### Arquitetura (TOGAF ADM)
| Documento | Conteúdo |
|---|---|
| [Índice da documentação](docs/README.md) | Mapa dos documentos por fase do TOGAF |
| [01 · Visão arquitetural](docs/arquitetura/01-visao-arquitetural.md) | Stakeholders, objetivos, requisitos, princípios |
| [02 · Arquitetura de negócio](docs/arquitetura/02-arquitetura-de-negocio.md) | Capacidades, contextos delimitados, linguagem ubíqua, regras, processos |
| [03 · Arquitetura de dados](docs/arquitetura/03-arquitetura-de-dados.md) | Modelos, propriedade dos dados, consistência, retenção |
| [04 · Arquitetura de aplicação](docs/arquitetura/04-arquitetura-de-aplicacao.md) | Organização do código, camadas, chassi, padrões, comportamento sob falha |
| [05 · Arquitetura de tecnologia](docs/arquitetura/05-arquitetura-de-tecnologia.md) | Stack, ambiente local, nuvem, escala, HA/DR |
| [06 · Segurança](docs/arquitetura/06-seguranca.md) | Modelo de ameaças, segredos, autenticação, criptografia, LGPD |
| [07 · Qualidade e resiliência](docs/arquitetura/07-qualidade-e-resiliencia.md) | Cenários de qualidade, observabilidade, alertas |
| [08 · Oportunidades e migração](docs/arquitetura/08-oportunidades-e-migracao.md) | Migração do legado, roadmap, o que ficou para a próxima iteração |
| [09 · Governança](docs/arquitetura/09-governanca.md) | Verificações automatizadas, gestão de mudanças |

### Diagramas C4
| Documento | Conteúdo |
|---|---|
| [C4 nível 1 — Contexto](docs/c4/c4-contexto.md) | Quem usa o sistema e com o que ele se integra |
| [C4 nível 2 — Containers](docs/c4/c4-containers.md) | APIs, workers, Gateway, broker e bancos |
| [C4 nível 3 — Componentes](docs/c4/c4-componentes.md) | Camadas e componentes de Lançamentos e Consolidado |
| [Modelo Structurizr](docs/c4/workspace.dsl) | Fonte formal dos diagramas (DSL) |

### Decisões (ADRs)
[Lista completa, com status e agrupamento por tema](docs/adr/README.md). As que mais moldam a solução:

| Decisão | ADR |
|---|---|
| Dois microsserviços de negócio com database-per-service e comunicação assíncrona | [0002](docs/adr/0002-microsservicos-lancamentos-e-consolidado.md) |
| Contratos de eventos sem tipo compartilhado entre serviços | [0004](docs/adr/0004-contratos-sem-projeto-compartilhado.md) |
| Consistência eventual explícita com projeção comutativa | [0006](docs/adr/0006-consistencia-eventual-e-projecao-comutativa.md) |
| Transactional Outbox + Inbox + Idempotency-Key | [0012](docs/adr/0012-transactional-outbox-e-inbox.md) |
| Clean Architecture com CQRS, Repository e Unit of Work | [0013](docs/adr/0013-clean-architecture.md) |
| Chassi técnico compartilhado, só com código técnico | [0017](docs/adr/0017-chassi-tecnico-compartilhado.md) |
| Minimal APIs em todos os serviços | [0018](docs/adr/0018-minimal-apis-em-todos-os-servicos.md) |
| DDD tático: agregados, Value Objects, validação no domínio | [0019](docs/adr/0019-ddd-tatico.md) |
| Paginação por cursor | [0020](docs/adr/0020-paginacao-por-cursor.md) |
| Workers em processos separados das APIs | [0021](docs/adr/0021-workers-em-processos-separados.md) |
| Teste de carga com k6 · Aspire para desenvolvimento local | [0016](docs/adr/0016-teste-de-carga-com-k6.md) · [0022](docs/adr/0022-aspire-apphost-para-desenvolvimento-local.md) |

### Contratos
| Documento | Conteúdo |
|---|---|
| [Contratos](docs/contratos/README.md) | Rotas, paginação, formato e códigos de erro, eventos |
| OpenAPI | [Lançamentos](docs/contratos/openapi-transactions.json) · [Consolidado](docs/contratos/openapi-consolidation.json) · [Identidade](docs/contratos/openapi-identity.json) |
| [AsyncAPI](docs/contratos/asyncapi.yaml) | Eventos `transaction.registered.v1` e `account.opened.v1`, com [exemplos](docs/contratos/exemplos) |

### Testes
| Documento | Conteúdo |
|---|---|
| [Estratégia de testes](docs/testes/estrategia-de-testes.md) | Pirâmide, como executar, resultados de carga |
| [Teste de carga (k6)](tests/load/README.md) | Cenários, parâmetros e critérios de aprovação |
| [Evidências de carga](docs/testes/evidencias) | Relatórios brutos das medições |

### Operação, infraestrutura e custos
| Documento | Conteúdo |
|---|---|
| [Runbooks](docs/operacao/runbooks.md) | DLQ, outbox acumulando, reconstrução do consolidado, rotação de segredos |
| [Infraestrutura como código](infra/terraform/README.md) | Terraform para Azure: módulos, ambientes dev e prod |
| [Estimativa de custos (FinOps)](docs/finops/estimativa-custos.md) | Custo por ambiente, custo unitário, cenários de crescimento, otimizações |

### Governança
| Documento | Conteúdo |
|---|---|
| [Política de licenças](docs/governanca/licencas.md) | Licenças permitidas e ferramentas externas |
| [Inventário de licenças](docs/governanca/inventario-licencas.md) | Dependências e respectivas licenças |

## Estrutura do repositório

```
├── src/
│   ├── BuildingBlocks/   # chassi técnico: Domain, Application, Infrastructure e ServiceDefaults
│   ├── API/              # Transactions.Api, Consolidation.Api, Identity.Api e Gateway
│   ├── Workers/          # Transactions.Worker (outbox) e Consolidation.Worker (consumidor)
│   ├── Application/      # casos de uso (CQRS) de Lançamentos e Consolidado
│   ├── Domain/           # agregados e Value Objects de Lançamentos e Consolidado
│   ├── Infrastructure/   # EF Core, repositórios, outbox, mensageria
│   ├── Aspire/           # CashFlow.AppHost (orquestração local)
│   ├── Tests/            # unitários, contrato, integração e gateway
│   └── Web/cashflow-web/ # Console Web + Nginx
├── tests/load/           # teste de carga (k6)
├── docker/               # Dockerfiles das APIs, dos workers e do Gateway
├── docs/                 # arquitetura, C4, ADRs, contratos, guias, testes, FinOps, runbooks
├── infra/                # Terraform (Azure) e modelo de custos
├── deploy/postgres/      # criação dos bancos (database-per-service)
├── scripts/              # geração de segredos, verificação de licenças
├── .github/              # CI (build, testes, licenças, containers + carga, Terraform) e Dependabot
└── docker-compose.yml
```

O detalhe de cada camada está em [04 · Arquitetura de aplicação](docs/arquitetura/04-arquitetura-de-aplicacao.md).

## Autor
Desenvolvido por **Eridani Campos** — [@eridanicampos](https://github.com/eridanicampos).
