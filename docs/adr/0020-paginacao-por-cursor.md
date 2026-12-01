---
status: accepted
date: 2026-11-25
---

# ADR-0020 — Paginação por cursor (keyset) nas listagens

- **Status:** Aceito
- **Data:** 2026-11-25

## Contexto
As duas listagens da API (extrato de lançamentos e consolidado diário) só tinham um teto de retorno: o extrato aceitava `limit` e devolvia os N mais recentes; o consolidado diário devolvia o período inteiro, até 366 dias. Não havia como buscar "os próximos". A avaliação técnica apontou a paginação incompleta. Para um extrato isso é uma falha funcional: uma conta com mais lançamentos no período do que o teto simplesmente não conseguia ver os demais.

O extrato tem duas características que pesam na escolha da técnica: a tabela `transactions` é **append-only e cresce sem limite** (retenção de 10 anos ou mais), e **recebe inserções enquanto o cliente pagina**, sempre no começo da lista (ordem do mais recente para o mais antigo).

## Decisão
Paginação por **cursor (keyset)** nas duas listagens, com o mesmo contrato:

```
GET /api/v1/accounts/{id}/transactions?from&to&pageSize&cursor
GET /api/v1/accounts/{id}/daily-balances?from&to&pageSize&cursor

{ "items": [...], "pageSize": 50, "nextCursor": "…" | null, "hasMore": true | false }
```

| | Extrato | Consolidado diário |
|---|---|---|
| Ordem | `occurredAt` decrescente, `id` decrescente (desempate) | data crescente |
| Chave do cursor | `occurredAt` + `id` do último item devolvido | última data devolvida |
| `pageSize` | padrão 50, máximo 200 | padrão 31, máximo 366 |

- O **cursor é opaco** para o cliente (Base64Url da chave de ordenação). Ele deve ser devolvido como veio; o formato interno pode mudar sem quebrar contrato.
- A próxima página é uma condição de intervalo sobre a chave (`occurred_at < :t OR (occurred_at = :t AND id < :id)`), não um `OFFSET`.
- Para saber se há próxima página a consulta busca `pageSize + 1` itens; o excedente não é devolvido. Não há `COUNT`.
- `pageSize` fora da faixa → 400 `pagination.invalid_page_size`. Cursor que não decodifica (ou, no consolidado, fora do período pedido) → 400 `pagination.invalid_cursor`.
- O parâmetro `limit` foi **removido**.
- No consolidado diário, o saldo de fechamento continua correto em qualquer página: o saldo de abertura da página é a soma dos dias anteriores ao primeiro dia devolvido.
- Os tipos (`PageRequest`, `PagedResult<T>`, `PageCursor`, `PaginationErrors`) ficam no chassi ([ADR-0017](0017-chassi-tecnico-compartilhado.md)); cada serviço define a ordenação e a chave do seu cursor.

## Cursor × offset

| Critério | Cursor (keyset) | Offset (`page`/`pageSize` ou `skip`/`take`) |
|---|---|---|
| Custo da página N | Constante: busca direto pela chave no índice | Cresce com N: o banco lê e descarta as linhas anteriores |
| Inserções durante a navegação | Estável: nenhum item se repete nem é pulado | Itens se deslocam: repetição ou salto entre páginas |
| Ir direto à página 37 | Não é possível | Possível |
| Total de itens / de páginas | Não informado | Informado (ao custo de um `COUNT`) |
| Mudar a ordenação | Exige outra chave de cursor (e índice) | Trivial |
| Complexidade | Maior: chave composta, desempate, cursor opaco | Mínima |

O extrato é o pior caso para offset: cresce sem limite e recebe inserções no topo durante a leitura. Com offset, um lançamento novo empurraria todos os itens uma posição e o cliente veria o último item da página anterior repetido na seguinte; em uma conciliação, isso é um erro difícil de notar.

## Alternativas consideradas
- **Offset/limit:** mais simples e permite pular páginas, mas com os dois problemas acima (custo crescente e instabilidade sob inserção). Rejeitada para o extrato; adotar offset só no consolidado diário criaria dois contratos de paginação na mesma API.
- **Manter só o teto (`limit`):** era o estado anterior e o problema apontado.
- **Cursor transparente** (o cliente envia `afterOccurredAt` e `afterId`): mais fácil de depurar, mas expõe a chave de ordenação como contrato e impede mudá-la depois.
- **Cursor assinado (HMAC):** evitaria que o cliente fabricasse cursores. Desnecessário aqui: o cursor só carrega uma posição na ordenação, a consulta continua filtrada pela conta da rota e pela autorização, e um cursor forjado no máximo devolve outra fatia dos mesmos dados a que o cliente já tem acesso.
- **Cabeçalho `Link` (RFC 8288) em vez de envelope:** padrão HTTP, mas pior de consumir no front e em scripts; o envelope com `nextCursor` é direto.

## Consequências
- ➕ O extrato inteiro é alcançável, com custo por página que não depende da profundidade.
- ➕ Navegação estável enquanto novos lançamentos chegam.
- ➕ Um único contrato de paginação para as duas listagens, implementado uma vez no chassi.
- ➖ **Quebra de contrato:** a resposta deixou de ser um array e passou a ser um envelope, e `limit` saiu. O console web foi atualizado; qualquer outro cliente precisa ser adaptado.
- ➖ **Sem total e sem salto de página.** Uma interface com "página 3 de 12" não é possível com este contrato; o console web percorre o consolidado diário seguindo `nextCursor` até `hasMore` ser falso.
- ➖ A ordenação é fixa. Ordenar o extrato por valor, por exemplo, exigiria outra chave de cursor e outro índice.
- ➖ O índice do extrato é `(account_id, occurred_at)` e não inclui o `id` do desempate. Lançamentos da mesma conta no mesmo instante são raros, então o filtro adicional custa pouco, mas não é uma busca puramente pelo índice. Estender o índice exigiria uma migration, fora do escopo desta mudança.
- ➖ No consolidado diário cada página faz uma consulta a mais (a soma dos dias anteriores, para o saldo de abertura).
- ➖ Sendo opaco, o cursor não pode ser montado nem inspecionado pelo cliente; depurar uma paginação exige decodificar o Base64Url.
