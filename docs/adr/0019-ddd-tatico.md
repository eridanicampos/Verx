---
status: accepted
date: 2026-11-25
---

# ADR-0019 — DDD tático: agregados, Value Objects e validação no domínio

- **Status:** Aceito
- **Data:** 2026-11-25
- **Revisa:** a organização do Domain e o fluxo de validação descritos no [ADR-0013](0013-clean-architecture.md)

## Contexto
O ADR-0013 separou as camadas, mas o domínio ficou raso. A avaliação técnica apontou três sintomas:

- **Obsessão por primitivos:** valor, documento, nome, chave de idempotência e período circulavam como `decimal`, `string` e `DateOnly`. Nada impedia passar um valor negativo ou um documento com letras para dentro do agregado.
- **Regras fora do domínio:** as regras de formato estavam nos validadores FluentValidation da camada de aplicação e, em alguns casos, na apresentação (header de idempotência, campo `type`). O domínio confiava que alguém tinha validado antes.
- **Pastas técnicas:** `Models`, `Enums`, `Helpers`, `Errors`, `Interfaces`. Para entender "conta" era preciso abrir cinco pastas.

## Decisão

### Agregados
- **Lançamentos:** `Account` é a raiz que protege a invariante de saldo. `Transaction` é um agregado próprio, imutável, e **só nasce por `Account.Register`** (a fábrica `Transaction.Create` é `internal`). Um lançamento não é carregado junto com a conta: o extrato é paginado e pode ter milhões de linhas, então a consistência entre os dois é garantida pela transação do caso de uso, não por navegação no agregado.
- **Consolidado:** `LedgerEntry`, `DailyBalance` e `ConsolidatedAccount`. `LedgerEntry.Create` devolve `Result`: a validação da mensagem recebida é regra de domínio, e o projetor converte a falha em `PermanentMessageException` (a mensagem vai para a DLQ, sem retry).
- Raízes herdam de `AggregateRoot` (chassi, [ADR-0017](0017-chassi-tecnico-compartilhado.md)), que coleta eventos de domínio.

### Value Objects
`sealed record` com construtor privado e fábrica `Create(...)` que devolve `Result<T>` com um erro de código específico. Depois de criado, o objeto é válido por construção.

| Value Object | Regra | Erros |
|---|---|---|
| `Money` | 2 casas decimais, moeda BRL | `money.invalid_scale`, `money.unsupported_currency` |
| `TransactionAmount` | maior que zero, até 10.000.000 | `transaction.invalid_amount`, `transaction.amount_exceeds_limit` |
| `OverdraftLimit` | entre 0 e 1.000.000 | `account.invalid_overdraft` |
| `HolderName` | obrigatório, até 200 caracteres | `account.holder_name_required`, `account.holder_name_too_long` |
| `Document` | CPF (11) ou CNPJ (14) dígitos ASCII; guarda só dígitos; `ToString()` devolve a forma mascarada | `account.invalid_document` |
| `IdempotencyKey` | obrigatória, até 100 caracteres, `[A-Za-z0-9_\-:.]` | `idempotency.key_required`, `idempotency.key_too_long`, `idempotency.key_invalid` |
| `TransactionDescription` | até 250 caracteres; vazio vira nulo | `transaction.description_too_long` |
| `TransactionType` | `credit` ou `debit` (parse no domínio) | `transaction.invalid_type` |
| `DateRange` (Consolidado) | `from <= to`, no máximo 366 dias | `balance.invalid_range` |

O mapeamento no EF Core usa conversores de valor e mantém as mesmas colunas: **não houve migration**.

### Onde vive cada validação

| Tipo de regra | Onde | Exemplo |
|---|---|---|
| Forma de um valor isolado | Value Object | Valor com mais de 2 casas; documento com 10 dígitos |
| Invariante que depende do estado do agregado | Agregado | `Account.Register`: saldo + limite, conta bloqueada |
| Regra entre agregados ou que depende do banco | Serviço de aplicação + constraint | Idempotência por `(conta, chave)`; um documento por conta (blind index único) |
| Tipo do dado HTTP (JSON válido, `Guid`, data) | Framework | `accountId` que não é um `Guid` |

Os validadores FluentValidation dos comandos **não repetem regra**: delegam à fábrica do Value Object com `MustBeValid` (`RuleFor(x => x.Amount).MustBeValid(TransactionAmount.Create)`), preservando o código e a mensagem do erro de domínio. O `ValidationBehavior` agrega todas as falhas em um erro `validation.failed` (HTTP 400) com a lista `errors[] { field, code, message }`. O handler monta os Value Objects e chama o serviço de aplicação já com tipos de domínio.

### Eventos de domínio
`Account.Open` levanta `AccountOpened` e `Account.Register` levanta `TransactionRegistered`. A camada de aplicação os traduz para os eventos de integração publicados (`AccountOpenedV1`, `TransactionRegisteredV1`) e os grava no outbox na mesma unidade de trabalho (`IOutbox.EnqueueEventsOf`). O domínio não conhece o contrato publicado; o JSON dos eventos não mudou (os testes de contrato continuam passando contra os mesmos exemplos).

### Organização
Pastas por agregado: `Accounts/`, `Transactions/`, `Shared/` em Lançamentos; `Ledger/`, `Balances/`, `Accounts/`, `Shared/` no Consolidado. Cada pasta reúne a entidade, seus Value Objects, erros, eventos e a interface do repositório. Um tipo por arquivo. As interfaces dos serviços de aplicação (`IAccountService`, `ITransactionService`, `IBalanceService`) saíram do Domain para o Application; repositórios e `IUnitOfWork` ficam no Domain.

## Alternativas consideradas
- **Manter o modelo com primitivos e validar só com FluentValidation:** menos código, e é o que a avaliação reprovou. A regra fica longe do dado e o domínio aceita estados inválidos se alguém esquecer o validador (por exemplo, no consumidor de mensagens, que não passa pelo pipeline de comandos).
- **Value Objects que lançam exceção no construtor:** garante a validade com menos cerimônia, mas transforma entrada inválida do usuário (caso esperado) em exceção, impede agregar várias falhas em uma resposta e contraria o padrão `Result` já adotado.
- **Validar só no handler, construindo os Value Objects (sem FluentValidation):** elimina a dupla passagem, mas a construção em sequência para no primeiro erro; o cliente corrigiria um campo por requisição. Manter o validador que delega dá a lista completa de erros sem duplicar regra.
- **Geradores de código para Value Objects (Vogen e similares):** reduzem o código repetitivo, com o custo de mais uma dependência e de código gerado no caminho de regras de negócio. Com nove Value Objects, escrever à mão é barato.
- **Despachar eventos de domínio por interceptor do EF Core ou mediador:** desacopla mais, mas torna implícito o momento em que o evento entra no outbox. A tradução explícita no serviço de aplicação deixa visível que evento e agregado são gravados na mesma transação, que é a garantia do [ADR-0012](0012-transactional-outbox-e-inbox.md).
- **`Transaction` como entidade interna de `Account`:** modelagem "de livro", mas obrigaria a carregar ou versionar a coleção de lançamentos com a conta. Inviável para contas com muito histórico.

## Consequências
- ➕ Estado inválido não é representável: quem recebe um `TransactionAmount` não precisa validar de novo. Vale também para o consumidor de mensagens, que não passa pelos validadores de comando.
- ➕ Cada regra tem um endereço e um código de erro estável; os testes unitários de domínio cobrem as regras sem banco nem HTTP.
- ➕ A estrutura de pastas fala a linguagem do negócio.
- ➖ **Mais tipos e mais arquivos** para um domínio pequeno: o Domain de Lançamentos passou a ter mais de vinte arquivos. É o custo de tornar as regras explícitas, e pesa mais em um sistema deste tamanho do que pesaria em um maior.
- ➖ **Cada Value Object é construído duas vezes por comando**: uma no validador (para coletar todos os erros) e outra no handler. O custo é desprezível, mas é uma redundância aceita em troca da lista completa de erros.
- ➖ **Quebra de contrato nos erros de validação:** `idempotency.key_required` e `transaction.invalid_type` deixaram de ser o `code` de topo e passaram a aparecer em `errors[].code`; o topo agora é sempre `validation.failed`. Cliente que decidia pelo `code` de topo precisa ler `errors`. Do mesmo modo, `Document` passou a aceitar só dígitos ASCII (dígitos de outros alfabetos, antes aceitos por `char.IsDigit`, são ignorados).
- ➖ `Result` não é verificado pelo compilador: acessar `.Value` de um resultado com falha lança exceção em tempo de execução. Depende de disciplina e de testes.
- ➖ Conversores de valor escondem a conversão do EF Core: consultas LINQ sobre propriedades que são Value Objects exigem cuidado para continuarem traduzíveis para SQL, e o erro só aparece em tempo de execução.
- ➖ `Money` só conhece BRL. Multi-moeda (fora do escopo) exigirá rever o tipo e as somas do consolidado.
- ➖ O Identity não recebeu o mesmo tratamento: continua com um modelo simples (`User`, `RefreshToken`, `PasswordPolicy`) por ser subdomínio de suporte substituível ([ADR-0008](0008-servico-de-identidade-proprio.md)). A padronização do domínio vale para os serviços de negócio.
