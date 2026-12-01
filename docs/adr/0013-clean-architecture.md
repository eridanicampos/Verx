---
status: accepted
date: 2026-10-29
---

# ADR-0013 — Clean Architecture com CQRS, Repository e Unit of Work

- **Status:** Aceito. Revisado em 2026-11-25: a decisão (camadas, CQRS, Repository e Unit of Work) continua valendo; o detalhamento de três pontos mudou e está em ADRs próprios. O texto abaixo já descreve o estado atual; o que mudou está em "Revisões".
- **Data:** 2026-10-29

## Contexto
O legado é difícil de manter porque mistura regras de negócio com infraestrutura. Precisamos de testabilidade (regras sem banco nem broker), de liberdade para trocar tecnologia e de convenções claras sobre onde fica cada coisa. A escolha desta arquitetura — Clean Architecture com CQRS, Repository e Unit of Work — é minha.

## Decisão
Cada serviço de negócio (Lançamentos e Consolidado) tem quatro projetos de camada e dois hosts (API e worker), agrupados na solução nas pastas abaixo:

| Pasta da solução | Projeto | Contém |
|---|---|---|
| **0 - BuildingBlocks** | `src/BuildingBlocks/*` | Chassi técnico compartilhado ([ADR-0017](0017-chassi-tecnico-compartilhado.md)) |
| **1 - Presentation** | `src/API/*.Api` | `Endpoints/` (Minimal APIs, um arquivo por recurso), `Contracts/` (requests HTTP), `Configuration/` (políticas de autorização e de rate limiting) ([ADR-0018](0018-minimal-apis-em-todos-os-servicos.md)) |
| **1 - Workers** | `src/Workers/*.Worker` | Hosts dos processos de mensageria: só composição e health ([ADR-0021](0021-workers-em-processos-separados.md)) |
| **2 - Application** | `src/Application/*.Application` | `<Feature>/Commands/<CasoDeUso>/` e `<Feature>/Queries/<CasoDeUso>/` (comando ou consulta + handler + validador), `<Feature>/Services/` (interface e implementação do serviço de aplicação), `Contracts/<Feature>/` (DTOs de resposta), `IntegrationEvents/` (Lançamentos), `Messages/` e `Projections/` (Consolidado), `Configuration/DependencyInjectionConfig` |
| **3 - Domain** | `src/Domain/*.Domain` | Uma pasta por agregado, com entidade, Value Objects, erros, eventos de domínio e interface de repositório; `Shared/` com `IUnitOfWork` e tipos comuns ([ADR-0019](0019-ddd-tatico.md)) |
| **4 - Infra** | `src/Infrastructure/*.Infrastructure` | `Context/` (DbContext), `EntityConfiguration/` (`XxxMap`), `Repository/`, `UnitOfWork/`, `Migrations/`, `Health/`, `Messaging/`, `Configurations/DependencyInjectionConfig`, mais `Outbox/` e `Security/` em Lançamentos |
| **5 - Tests** | `src/Tests/*` | Unitários, contrato, integração e gateway. O teste de carga fica em [`tests/load`](../../tests/load/README.md) (k6, [ADR-0016](0016-teste-de-carga-com-k6.md)) |
| **6 - Aspire** | `src/Aspire/CashFlow.AppHost` | Orquestração do ambiente de desenvolvimento ([ADR-0022](0022-aspire-apphost-para-desenvolvimento-local.md)) |

Dependências apontam para dentro: `Api → Application → Domain` e `Infrastructure → Application/Domain`. A Api e o Worker referenciam a Infrastructure apenas para compor a injeção de dependência. Cada camada referencia o projeto correspondente do chassi; os serviços não se referenciam.

Fluxo de uma escrita: `Endpoint → ICommandHandler (ValidationBehavior → XxxCommandHandler) → IXxxService → IUnitOfWork (repositórios) + CommitAsync()`. Leituras: `Endpoint → IQueryHandler → IXxxService → IUnitOfWork (repositórios)`. O endpoint só traduz HTTP em comando ou consulta e `Result` em resposta. O handler monta os Value Objects, chama o serviço e converte o resultado em DTO; idempotência, retentativas por concorrência e gravação no outbox ficam no serviço de aplicação; as regras de formato ficam nos Value Objects e as invariantes de cada agregado no próprio agregado (`Account.Register`).

No Consolidado, os projetores de mensagens (`TransactionRegisteredProjector`) usam o `IUnitOfWork` diretamente, pois a unidade de trabalho é uma mensagem do broker e não um caso de uso HTTP. Eles rodam no worker.

### Convenções
- Camadas, nomes de pastas e agrupamento da solução (0 a 6).
- Contratos `ICommand`/`ICommandHandler`/`IQuery`/`IQueryHandler` e o `ValidationBehavior` com FluentValidation aplicado somente a comandos (tipos do chassi).
- Comandos e consultas como `sealed record`, com sufixos `Command`, `Query`, `CommandHandler`, `QueryHandler` e `CommandValidator`.
- Interfaces de repositório e `IUnitOfWork` no Domain; implementações em `Repository/` e `UnitOfWork/` na Infrastructure; mapeamentos EF como `XxxMap : IEntityTypeConfiguration<T>`.
- Endpoints em classes estáticas `<Recurso>Endpoints`, com política de autorização declarada na rota, e DI por métodos de extensão (`AddApiDefaults`, `AddApplication`, `AddInfrastructure`).
- Um tipo de nível superior por arquivo.

### Escolhas de implementação, e por quê
| Em vez de | Aqui | Motivo |
|---|---|---|
| MediatR 12 | Handlers resolvidos direto pela DI, com o `ValidationBehavior` como decorator | MediatR 13+ tem licença comercial ([ADR-0007](0007-bibliotecas-e-licencas.md)); o contrato dos handlers é o mesmo |
| `ResultWrapper<T>` e exceções tipadas convertidas em HTTP por middleware | `Result<T>`/`Error` mapeados para ProblemDetails (RFC 9457) por `Error.ToProblem()`, no chassi | Um único formato de resposta; exceções só para o que é excepcional (concorrência otimista, unicidade) |
| Repositórios injetados individualmente em cada handler | `IUnitOfWork` expõe os repositórios (`AccountRepository`, `TransactionRepository`) e também `CommitAsync` e `Reset` | Os repositórios compartilham o mesmo `DbContext`; ao passar pela unidade de trabalho, leitura, escrita e commit ficam na mesma transação e o serviço recebe uma única dependência |
| Regras de orquestração no handler | Serviço de aplicação (`IXxxService` e implementação em `Application/<Feature>/Services`) concentra a orquestração; o handler só delega | O fluxo de registro de lançamento (idempotência por chave, retentativa em conflito de concorrência, outbox) é reutilizável e testável sem o pipeline de comandos; handlers de comando e de consulta compartilham as mesmas regras de acesso (por exemplo, conta inexistente) |
| `Entity` com auditoria e soft delete | `Entity` com `Id`; lançamentos são imutáveis e nunca apagados | Em livro-razão a correção é um novo lançamento, não uma exclusão lógica |
| Mapster | Mapeamento explícito (`XxxResponse.From`) | Poucos DTOs; evita reflexão e mantém o mapeamento visível |

## Alternativas consideradas
- **MediatR e `ResultWrapper`:** trariam a dependência de licença comercial e dois padrões de erro.
- **Sem camada de serviço (regras no handler, repositórios injetados):** descartada, porque o handler passaria a misturar tradução de contrato com orquestração, e consultas e comandos duplicariam regras comuns.
- **Projeto único por serviço (só pastas):** menos projetos, mas o compilador não impede violações de camada. É o que o Identity usa, por ser pequeno ([ADR-0008](0008-servico-de-identidade-proprio.md)).
- **Vertical Slice (uma pasta por caso de uso atravessando as camadas):** menos navegação entre projetos para alterar um caso de uso, mas a fronteira do domínio deixa de ser imposta pelo compilador. Com dois serviços pequenos, a previsibilidade das camadas pesou mais.

## Consequências
- ➕ Comandos, consultas, repositórios e mapeamentos ficam sempre nos mesmos lugares, previsíveis para quem chega ao código.
- ➕ Regras de domínio cobertas por testes unitários rápidos; trocar RabbitMQ ou PostgreSQL afeta só a Infrastructure.
- ➖ Mais projetos e algum mapeamento explícito entre camadas: uma mudança simples (um campo novo) toca request, comando, serviço, entidade, mapeamento EF e DTO de resposta.
- ➖ A camada de serviço entre handler e domínio é um nível a mais de indireção; em casos de uso triviais (consultar conta) o handler e o serviço quase só repassam a chamada.

## Revisões
| Data | O que mudou | Onde está a decisão |
|---|---|---|
| 2026-11-25 | Controllers (`ApiControllerBase`) substituídos por Minimal APIs nos serviços de negócio. A versão original mantinha controllers e dizia que Minimal APIs eram para "serviços de suporte pequenos"; esse argumento foi abandonado | [ADR-0018](0018-minimal-apis-em-todos-os-servicos.md) |
| 2026-11-25 | Domain reorganizado por agregado, com Value Objects e eventos de domínio. A versão original usava pastas `Entities/Abstracts`, `Models`, `Enums`, `Errors`, `Exceptions`, `Helpers` e `Interfaces`, e as interfaces de serviço ficavam no Domain | [ADR-0019](0019-ddd-tatico.md) |
| 2026-11-25 | `ICommand`/`IQuery`, `ValidationBehavior`, `Entity`, `Result` e a configuração de hospedagem saíram de cada serviço para o chassi | [ADR-0017](0017-chassi-tecnico-compartilhado.md) |
| 2026-11-25 | Hosts de worker separados das APIs | [ADR-0021](0021-workers-em-processos-separados.md) |
| 2026-11-25 | Projeto `CashFlow.LoadTest` removido de `src/Tests` | [ADR-0016](0016-teste-de-carga-com-k6.md) |
