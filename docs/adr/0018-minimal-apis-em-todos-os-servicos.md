---
status: accepted
date: 2026-11-25
---

# ADR-0018 — Minimal APIs em todos os serviços

- **Status:** Aceito
- **Data:** 2026-11-25
- **Revisa:** a camada de apresentação descrita no [ADR-0013](0013-clean-architecture.md)

## Contexto
A solução tinha dois estilos de apresentação: Identity e Gateway em Minimal APIs e os serviços de negócio (Lançamentos e Consolidado) em Controllers, com uma classe base (`ApiControllerBase`) para converter `Result` em ProblemDetails. O ADR-0013 justificava a diferença dizendo que Minimal APIs serviam a "serviços de suporte pequenos". A avaliação técnica apontou a falta de padronização, e com razão: o argumento não se sustentava, porque os serviços de negócio têm ao todo seis endpoints e os controllers não usavam nada que só o MVC oferece. Quem lia o código precisava conhecer dois jeitos de declarar rota, autorização, rate limiting e metadados de OpenAPI.

## Decisão
Os três serviços (Identity, Lançamentos e Consolidado) usam **Minimal APIs**. Os controllers e a classe base foram removidos.

Estrutura da camada de apresentação de cada API:

- `Endpoints/<Recurso>Endpoints.cs`: classe estática com `Map<Recurso>Endpoints`, um arquivo por recurso (`AccountsEndpoints`, `TransactionsEndpoints`, `BalancesEndpoints`, `AuthEndpoints`). Os serviços de negócio agrupam as rotas em `MapGroup("/api/v1")`.
- `Contracts/`: requests HTTP, um `record` por arquivo.
- `Configuration/`: políticas de autorização e de rate limiting do serviço. O que é comum (JWT, ProblemDetails, health, OpenAPI) vem do chassi ([ADR-0017](0017-chassi-tecnico-compartilhado.md)).

O endpoint **só traduz**: HTTP → comando ou consulta, e `Result` → `IResult` (`Error.ToProblem()` do `ServiceDefaults`). Não há validação no endpoint: o header `Idempotency-Key` e o campo `type` chegam crus ao comando, e as regras ficam no domínio ([ADR-0019](0019-ddd-tatico.md)). Autorização (`RequireAuthorization` com política por escopo), rate limiting (`RequireRateLimiting`) e metadados de OpenAPI (`WithName`, `WithSummary`, `Produces`, `ProducesProblem`) são declarados na própria rota.

A escolha segue a orientação da Microsoft em [APIs overview](https://learn.microsoft.com/aspnet/core/fundamentals/apis) (Microsoft Learn), que recomenda Minimal APIs para projetos novos e trata Controllers como a alternativa para quem precisa de recursos específicos do MVC.

## Minimal APIs × Controllers

| Critério | Minimal APIs | Controllers |
|---|---|---|
| Cerimônia | Rota, política e metadados em uma chamada encadeada | Classe, atributos, classe base, convenções |
| Descoberta de rotas | Explícita: o que não for mapeado no `Program.cs` não existe | Por convenção: basta a classe existir |
| Dependências | Injetadas por parâmetro, por endpoint | Por construtor: o controller recebe tudo o que qualquer ação usa |
| Custo por requisição | Sem o pipeline do MVC (filtros de ação, model binders, formatadores) | Pipeline completo do MVC |
| Erro de binding | 400 sem detalhe por campo; o formato é responsabilidade nossa | `[ApiController]` devolve `ValidationProblemDetails` pronto |
| Recursos do MVC | Não tem negociação de conteúdo com vários formatadores, `JsonPatch`, OData nem filtros de ação (há filtros de endpoint) | Tem todos |
| AOT nativo | Suportado | Não suportado |
| Familiaridade | Mais recente; parte dos times ainda pensa em MVC | Conhecido por praticamente todo desenvolvedor .NET |

Nenhum dos recursos exclusivos do MVC é usado aqui: as APIs falam só JSON, a validação é feita na camada de aplicação e o tratamento de erro é um só.

## Alternativas consideradas
- **Padronizar em Controllers** (converter o Identity): também resolveria a inconsistência e é a opção mais familiar. Rejeitada porque manteria o pipeline do MVC sem usar nada dele, iria contra a recomendação atual da plataforma para projetos novos e deixaria o Gateway (que não tem como ser controller) como exceção.
- **Manter os dois estilos:** era o estado anterior; o custo é cognitivo e de manutenção duplicada (dois mapeamentos de erro, duas formas de declarar política).
- **Bibliotecas sobre Minimal APIs (FastEndpoints, Carter):** organizam um endpoint por classe e trazem validação integrada, mas acrescentam dependência e convenções de terceiros para resolver um problema que seis endpoints não têm ([ADR-0007](0007-bibliotecas-e-licencas.md) pede o mínimo de dependências).

## Consequências
- ➕ Um único estilo nos três serviços e no Gateway; rota, autorização, rate limiting e contrato OpenAPI ficam visíveis no mesmo lugar.
- ➕ `ApiControllerBase` deixou de existir: a conversão `Error → ProblemDetails` é uma função do chassi, usada também onde não há controller.
- ➕ O endpoint recebe só as dependências que usa, o que deixa explícito quando ele começa a fazer mais do que traduzir.
- ➖ **O formato do erro de binding mudou** (quebra de contrato para quem dependia dele). Antes, `[ApiController]` respondia `ValidationProblemDetails` com um dicionário `errors` por campo. Agora, corpo JSON malformado ou parâmetro de tipo errado (por exemplo `pageSize=abc`) respondem um ProblemDetails 400 com `code: "request.malformed"` e sem `errors` (o framework não diz qual campo falhou). Campos ausentes ou inválidos continuam detalhados, mas pela validação da aplicação (`validation.failed` com `errors[] { field, code, message }`).
- ➖ **O padrão do framework para erro de binding difere por ambiente.** O ASP.NET Core liga `RouteHandlerOptions.ThrowOnBadRequest` em `Development`, e a exceção cairia no tratador global como 500. O chassi (`AddApiDefaults`) desliga a opção, para a resposta ser 400 em qualquer ambiente, e acrescenta o `code` pelo `CustomizeProblemDetails`. É um detalhe que precisa ser lembrado em todo host novo que não use o chassi.
- ➖ Sem descoberta por convenção: um `Map<Recurso>Endpoints` esquecido no `Program.cs` tira o recurso do ar sem erro de compilação. Os testes de integração de cada rota são a proteção.
- ➖ Os handlers de endpoint são métodos estáticos privados; são exercitados por testes de integração (`WebApplicationFactory`), não por teste unitário direto. Como o endpoint só traduz, a lógica testável unitariamente está nos handlers de comando e no domínio.
- ➖ Sem a divisão natural que uma classe de controller impõe, um arquivo de endpoints pode crescer demais. A convenção de um arquivo por recurso é mantida por revisão.
