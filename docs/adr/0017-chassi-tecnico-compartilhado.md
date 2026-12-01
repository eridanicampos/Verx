---
status: accepted
date: 2026-11-25
---

# ADR-0017 — Chassi técnico compartilhado (BuildingBlocks + ServiceDefaults)

- **Status:** Aceito
- **Data:** 2026-11-25
- **Revisa parcialmente:** [ADR-0004](0004-contratos-sem-projeto-compartilhado.md) (a parte que proibia qualquer projeto compartilhado; a regra sobre contratos de eventos continua valendo)

## Contexto
O ADR-0004 proibiu qualquer projeto compartilhado entre os serviços e aceitou "pequenas duplicações (~100 linhas)" de `Result`, `SnakeCaseNamingExtensions` e conexão RabbitMQ. A intenção era evitar o monólito distribuído que o antigo `CashFlow.Shared` criava ao carregar DTOs de eventos.

Na prática a duplicação não ficou em 100 linhas. Cada serviço repetia, com pequenas variações:

- **hospedagem**: leitura de segredos por arquivo, endurecimento do Kestrel, log JSON + OpenTelemetry, autenticação JWT e políticas por escopo, rate limiting com `Retry-After`, cabeçalhos de segurança, forwarded headers, conversão de erro em ProblemDetails, endpoints de health, OpenAPI e aplicação de migrations;
- **aplicação**: `ICommand`/`IQuery`, handlers e o `ValidationBehavior`;
- **domínio**: `Entity`, `Result`, `Error`.

A avaliação técnica apontou isso como falta de reaproveitamento. O risco concreto não é estético: são cópias de **código de segurança e de operação**. Um cabeçalho de segurança ou uma regra de validação de token corrigidos em um serviço e esquecidos em outro é um defeito que nenhum teste de um serviço isolado acusa. Com os workers em processos próprios ([ADR-0021](0021-workers-em-processos-separados.md)) o número de hosts subiu para seis (três APIs, dois workers e o Gateway), e cada um repetiria o mesmo bloco.

## Decisão
Criar um chassi técnico em `src/BuildingBlocks`, com quatro projetos:

| Projeto | Conteúdo | Dependências |
|---|---|---|
| `CashFlow.BuildingBlocks.Domain` | `Entity`, `AggregateRoot` (coleta `IDomainEvent`), `Result`/`Result<T>`, `Error`, `ErrorType`, `ErrorDetail` | nenhuma |
| `CashFlow.BuildingBlocks.Application` | `ICommand`/`ICommandHandler`/`IQuery`/`IQueryHandler`, `ValidationBehavior`, registro de handlers, `MustBeValid`, paginação por cursor (`PageRequest`, `PagedResult<T>`, `PageCursor`) | FluentValidation |
| `CashFlow.BuildingBlocks.Infrastructure` | `SnakeCaseNamingExtensions`, `RabbitMqConnection` e opções de conexão | EF Core, RabbitMQ.Client |
| `CashFlow.ServiceDefaults` | segredos por arquivo, Kestrel, observabilidade, autenticação JWT, rate limiting, cabeçalhos de segurança, forwarded headers, `Error → ProblemDetails`, health, OpenAPI/Scalar, migrator | ASP.NET Core |

Regras:

1. **Só código técnico transversal.** Nenhum tipo de negócio entra no chassi: nada de `Money`, `Account`, DTOs de resposta ou regras de um serviço. O teste é simples: o tipo faria sentido em um sistema que não fosse financeiro? Se não, fica no serviço.
2. **Contratos de eventos continuam separados por serviço.** O produtor mantém `Transactions.Application/IntegrationEvents`, o consumidor mantém seu modelo de leitura em `Consolidation.Application/Messages`, e os dois lados validam contra os mesmos exemplos JSON. Esta parte do ADR-0004 não muda.
3. **Dependências apontam para o chassi, nunca entre serviços:** `*.Domain → BuildingBlocks.Domain`, `*.Application → BuildingBlocks.Application`, `*.Infrastructure → BuildingBlocks.Infrastructure`, `*.Api`/`*.Worker`/Gateway `→ ServiceDefaults`. Transactions não referencia nada de Consolidation e vice-versa.
4. O chassi é consumido por **referência de projeto**, dentro do mesmo repositório e da mesma solução.

### Por que o chassi é aceitável e o `Shared` de contratos não era
O acoplamento que o ADR-0004 combate é o de **ciclo de release de negócio**: quando o produtor muda um evento, o consumidor não pode ser obrigado a recompilar e implantar junto. Um DTO de evento compartilhado cria exatamente essa obrigação, porque ele muda toda vez que o negócio do produtor muda.

Código técnico muda por outro motivo e em outro ritmo (atualização de framework, correção de segurança, novo padrão de observabilidade), e nesses casos **queremos** que todos os serviços recebam a mudança juntos. Compartilhar o que muda junto e separar o que muda em ritmos diferentes é o critério; duplicação × acoplamento é consequência dele, não o ponto de partida.

## Alternativas consideradas
- **Manter o ADR-0004 como estava (duplicar tudo):** preserva a independência total de compilação, mas a duplicação já era de centenas de linhas por serviço, em código sensível, e cresceria com os workers. Rejeitada.
- **Pacotes NuGet internos versionados (SemVer):** é o desenho correto quando cada serviço vive em seu próprio repositório, porque cada um escolhe quando atualizar. Aqui os serviços estão em um monorepo com uma solução e um pipeline; pacote interno exigiria feed, versionamento e publicação para obter um isolamento que o repositório único já não oferece. Fica registrado como evolução se os repositórios forem separados.
- **Arquivos compartilhados por link (`<Compile Include="..." Link="...">`):** elimina a referência binária, mas mantém a dependência de código-fonte, esconde o compartilhamento e complica a depuração. Rejeitada.
- **Um único projeto `Common`/`Shared`:** mais simples, mas obrigaria o Domain a referenciar ASP.NET Core e EF Core, e a experiência mostra que um projeto único vira depósito. A divisão em quatro mantém o `BuildingBlocks.Domain` sem dependência externa e torna visível o que cada camada pode usar.
- **Trazer também os contratos de eventos para o chassi:** reduziria mais código, e é justamente o monólito distribuído do ADR-0004. Rejeitada.

## Consequências
- ➕ Uma correção de segurança ou de observabilidade é feita em um lugar e vale para os seis hosts.
- ➕ Um serviço novo sobe com poucas linhas de `Program.cs`; APIs e workers têm o mesmo comportamento operacional (health, logs, segredos).
- ➕ Os serviços continuam sem se referenciar; o deploy independente por mudança de **negócio** é preservado.
- ➖ **O acoplamento de compilação voltou para o código técnico.** Alterar o `ServiceDefaults` recompila e exige reimplantar todos os serviços; o raio de impacto de um erro no chassi é o sistema inteiro. É uma troca consciente: menos duplicação, mais impacto por mudança.
- ➖ O ADR-0004 dizia "não existe projeto compartilhado"; agora existe, e a fronteira ("só técnico") depende de disciplina. **Não há teste de arquitetura automatizado que impeça um tipo de negócio no chassi**; hoje a regra é verificada em revisão de código. Adicionar esse teste (por exemplo, com reflexão sobre os assemblies) é uma melhoria pendente.
- ➖ Todos os Dockerfiles passam a copiar `src/BuildingBlocks`; uma mudança no chassi invalida o cache de build de todas as imagens.
- ➖ Abstrações do chassi tendem a acumular parâmetros para atender a exceções de cada serviço. O Identity, por exemplo, não usa o pipeline padrão de API protegida (`UseApiDefaults`) porque emite tokens em vez de validá-los, e monta o próprio pipeline com as peças do chassi.
