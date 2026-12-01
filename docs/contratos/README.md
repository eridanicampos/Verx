# Contratos

Referência dos contratos públicos do CashFlow: APIs REST, formato de erro, paginação e eventos.

| Artefato | Arquivo | Origem |
|---|---|---|
| OpenAPI — Lançamentos | [`openapi-transactions.json`](openapi-transactions.json) | Gerado pela API (`/openapi/v1.json`) |
| OpenAPI — Consolidado | [`openapi-consolidation.json`](openapi-consolidation.json) | Gerado pela API (`/openapi/v1.json`) |
| OpenAPI — Identidade | [`openapi-identity.json`](openapi-identity.json) | Gerado pela API (`/openapi/v1.json`) |
| AsyncAPI — eventos | [`asyncapi.yaml`](asyncapi.yaml) | Escrito à mão; o produtor é dono do contrato ([ADR-0004](../adr/0004-contratos-sem-projeto-compartilhado.md)) |
| Exemplos de eventos | [`exemplos/`](exemplos) | Usados pelos testes de contrato dos dois lados |

Os arquivos OpenAPI são cópias do documento que cada API expõe em `Development`. Para regenerar, suba a API (por exemplo `dotnet run --project src/API/CashFlow.Transactions.Api`, com o PostgreSQL no ar) e salve `http://localhost:<porta>/openapi/v1.json` (portas 5001, 5002 e 5003). A interface navegável fica em `/scalar`. Fora de `Development` o documento não é exposto.

## Rotas (via Gateway)

| Método | Rota | Serviço | Escopo | Observações |
|---|---|---|---|---|
| POST | `/auth/token` | Identidade | anônimo | Rate limit de login; `useCookie` para o front |
| POST | `/auth/refresh` | Identidade | refresh token | Rotação e detecção de reuso |
| POST | `/auth/revoke` | Identidade | refresh token | Logout (revoga a cadeia) |
| GET | `/.well-known/openid-configuration`, `/.well-known/jwks.json` | Identidade | anônimo | Discovery e JWKS (fora do OpenAPI) |
| POST | `/api/v1/accounts` | Lançamentos | `transactions:write` | Documento cifrado; resposta com documento mascarado |
| GET | `/api/v1/accounts/{accountId}` | Lançamentos | `transactions:read` | Saldo transacional (fonte da verdade) |
| POST | `/api/v1/accounts/{accountId}/transactions` | Lançamentos | `transactions:write` | Header `Idempotency-Key` obrigatório; 201, ou 200 em replay |
| GET | `/api/v1/accounts/{accountId}/transactions?from&to&pageSize&cursor` | Lançamentos | `transactions:read` | Extrato, do mais recente para o mais antigo, paginado |
| GET | `/api/v1/accounts/{accountId}/balance?at` | Consolidado | `balances:read` | Saldo em qualquer instante (padrão: agora) |
| GET | `/api/v1/accounts/{accountId}/daily-balances?from&to&pageSize&cursor` | Consolidado | `balances:read` | Consolidado diário em ordem de data, paginado; `from` e `to` obrigatórios, até 366 dias |

Todas as APIs e os workers expõem `/health/live` e `/health/ready`, sem autenticação. Os workers não expõem mais nada.

## Paginação

As duas listagens usam paginação por cursor ([ADR-0020](../adr/0020-paginacao-por-cursor.md)).

| Listagem | Ordem | `pageSize` padrão | `pageSize` máximo |
|---|---|---:|---:|
| `/transactions` | `occurredAt` decrescente, `id` decrescente | 50 | 200 |
| `/daily-balances` | `date` crescente | 31 | 366 |

Resposta:

```json
{
  "items": [ { "id": "…", "type": "credit", "amount": 10.00, "balanceAfter": 30.00, "occurredAt": "2026-11-25T21:53:53.25147+00:00" } ],
  "pageSize": 2,
  "nextCursor": "NjM5MzEyNDA0MzMxMTgyNDEwfDAx…",
  "hasMore": true
}
```

- Para a próxima página, repita a chamada com `cursor=<nextCursor>` e os mesmos `from`/`to`.
- `nextCursor` é `null` e `hasMore` é `false` na última página.
- O cursor é **opaco**: não monte nem interprete; apenas reenvie (codificado para URL).
- Não há total de itens nem acesso direto a uma página.
- O parâmetro `limit`, que existia antes, **foi removido** e é ignorado se enviado.
- No consolidado diário, `closingBalance` é o saldo acumulado até aquele dia em qualquer página.

## Erros

Erros de negócio e de validação seguem **RFC 9457 (Problem Details)**, com `Content-Type: application/problem+json`. O código estável do erro vem em `title` e na extensão `code`; `detail` traz a mensagem em português e `traceId` permite localizar a requisição nos logs.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "account.not_found",
  "status": 404,
  "detail": "Conta não encontrada.",
  "code": "account.not_found",
  "traceId": "00-ce67a5e725b8ad9889c7c926501f5509-6989e180913f6185-01"
}
```

### Validação (400 `validation.failed`)

Quando um comando viola regras de formato, o `code` de topo é sempre `validation.failed` e **todas** as violações vêm na extensão `errors`, cada uma com o campo (como o cliente o enviou), o código específico e a mensagem:

```json
{
  "title": "validation.failed",
  "status": 400,
  "detail": "holderName: O nome do titular é obrigatório.; holderDocument: Documento deve ser um CPF (11 dígitos) ou CNPJ (14 dígitos).",
  "code": "validation.failed",
  "errors": [
    { "field": "holderName", "code": "account.holder_name_required", "message": "O nome do titular é obrigatório." },
    { "field": "holderDocument", "code": "account.invalid_document", "message": "Documento deve ser um CPF (11 dígitos) ou CNPJ (14 dígitos)." }
  ]
}
```

Códigos que aparecem em `errors[].code`:

| Campo | Códigos |
|---|---|
| `holderName` | `account.holder_name_required`, `account.holder_name_too_long` (máx. 200) |
| `holderDocument` | `account.invalid_document` (CPF com 11 ou CNPJ com 14 dígitos; pontuação é ignorada) |
| `overdraftLimit` | `account.invalid_overdraft` (0 a 1.000.000), `money.invalid_scale` |
| `type` | `transaction.invalid_type` (`credit` ou `debit`) |
| `amount` | `transaction.invalid_amount` (maior que zero), `transaction.amount_exceeds_limit` (até 10.000.000), `money.invalid_scale` (até 2 casas) |
| `description` | `transaction.description_too_long` (máx. 250) |
| `idempotencyKey` | `idempotency.key_required`, `idempotency.key_too_long` (máx. 100), `idempotency.key_invalid` (letras, dígitos, `-`, `_`, `:`, `.`) |

### Demais códigos

| HTTP | `code` | Quando |
|---|---|---|
| 400 | `pagination.invalid_page_size` | `pageSize` menor que 1 ou acima do máximo da listagem |
| 400 | `pagination.invalid_cursor` | Cursor que não decodifica ou, no consolidado diário, fora do período pedido |
| 400 | `balance.invalid_range` | `from` depois de `to`, ou período maior que 366 dias |
| 400 | `auth.invalid_request`, `auth.refresh_token_required` | Identidade: corpo sem os campos necessários |
| 401 | `auth.invalid_grant` | Identidade: credenciais ou refresh token inválidos |
| 404 | `account.not_found` | Lançamentos: conta inexistente, inclusive `accountId` igual ao Guid vazio |
| 404 | `balance.account_not_found` | Consolidado: conta ainda não projetada ou inexistente |
| 409 | `idempotency.key_reused` | Mesma `Idempotency-Key` com corpo diferente |
| 409 | `account.duplicate_holder` | Já existe conta para o documento |
| 409 | `transaction.concurrency_conflict` | Contenção na conta esgotou as retentativas; repetir com a mesma chave |
| 422 | `account.insufficient_funds` | Débito levaria o saldo abaixo do limite |
| 422 | `account.inactive` | Conta bloqueada |
| 423 | `auth.locked_out` | Identidade: conta bloqueada por excesso de tentativas |
| 400 | `request.malformed` | Corpo JSON malformado ou parâmetro de tipo errado (`pageSize=abc`, `from=ontem`, `from`/`to` ausentes no consolidado diário); sem `errors` |

### Respostas sem `code`

| HTTP | Quando | Corpo |
|---|---|---|
| 401 / 403 | Token ausente, inválido ou expirado · escopo insuficiente | Sem corpo de erro de negócio |
| 404 | `accountId` que não é um Guid (a rota exige `guid` e não casa) | Sem `code` |
| 429 | Rate limit no Gateway, nas APIs ou no login | Header `Retry-After` |

O erro de binding **não** é mais um `ValidationProblemDetails` (dicionário `errors` por campo), como era com Controllers; ver [ADR-0018](../adr/0018-minimal-apis-em-todos-os-servicos.md). A resposta é a mesma em qualquer ambiente.

Os erros do Identity trazem o código apenas em `title`, sem a extensão `code`.

## Eventos

| Evento | Produtor | Consumidor | Exemplo |
|---|---|---|---|
| `transaction.registered.v1` | Lançamentos (worker do outbox) | Consolidado (worker consumidor) | [`exemplos/transaction.registered.v1.json`](exemplos/transaction.registered.v1.json) |
| `account.opened.v1` | Lançamentos (worker do outbox) | Consolidado (worker consumidor) | [`exemplos/account.opened.v1.json`](exemplos/account.opened.v1.json) |

Os eventos não carregam dados pessoais. O produtor e o consumidor não compartilham tipos: cada lado tem o seu modelo e os dois são testados contra os mesmos exemplos (`ProducerContractTests` e `ConsumerContractTests`). Versão no nome do evento; mudança incompatível é um evento `.v2` publicado em paralelo.
