# 2. Arquitetura de Negócio (TOGAF ADM — Fase B)

## 2.1 Mapa de capacidades

```mermaid
flowchart TB
    subgraph Core["Capacidades centrais (core domain)"]
        A[Gestão de Lançamentos<br/>crédito · débito · extrato]
        B[Posição Consolidada<br/>saldo em T · consolidado diário]
    end
    subgraph Suporte["Capacidades de suporte"]
        C[Gestão de Contas<br/>abertura · limite · bloqueio]
        D[Identidade e Acesso]
    end
    subgraph Genericas["Capacidades genéricas"]
        E[Observabilidade e Auditoria]
        F[Gestão de Segredos]
    end
    A --> B
    C --> A
    D --> A & B
```

## 2.2 Contextos delimitados (DDD) e mapa de contexto

| Contexto | Tipo | Modelo | Serviço |
|---|---|---|---|
| **Lançamentos** | Core | Agregado `Account` (saldo, limite, versão) + `Transaction` imutável, criada só por `Account.Register`; Value Objects `Money`, `TransactionAmount`, `OverdraftLimit`, `HolderName`, `Document`, `IdempotencyKey`, `TransactionDescription` | CashFlow.Transactions |
| **Consolidação** | Core (leitura) | `LedgerEntry`, `DailyBalance`, `ConsolidatedAccount`; Value Object `DateRange` | CashFlow.Consolidation |
| **Identidade** | Suporte | `User`, `RefreshToken`, papéis/escopos | CashFlow.Identity |

Relação: **Lançamentos (upstream) → Consolidação (downstream)** no padrão *Published Language* (eventos versionados documentados em AsyncAPI). A Consolidação não conhece dados pessoais — apenas `AccountId`. O modelo tático (agregados, Value Objects, onde vive cada validação) está no [ADR-0019](../adr/0019-ddd-tatico.md).

## 2.3 Linguagem ubíqua

| Termo | Definição |
|---|---|
| **Lançamento** | Movimentação financeira imutável (crédito ou débito) em uma conta. Correções são novos lançamentos (estorno), nunca alteração. |
| **Crédito / Débito** | Entrada / saída de valor. Valores sempre positivos; o tipo define o sinal. |
| **Saldo transacional** | Saldo corrente mantido pelo agregado `Account`; fonte da verdade. |
| **Limite (cheque especial)** | Valor que o saldo pode ficar negativo. Débito que ultrapasse `-limite` é rejeitado. |
| **Posição consolidada** | Saldo calculado pela Consolidação para um instante T a partir dos lançamentos projetados. |
| **Consolidado diário** | Totais de créditos e débitos de uma conta em uma data contábil (UTC) e o saldo de fechamento acumulado. |
| **Chave de idempotência** | Identificador fornecido pelo cliente por intenção de lançamento; repetir a chave não repete o efeito. |
| **Defasagem** | Diferença temporal entre o último lançamento efetivado e o último consolidado (`lastEntryAt`). |

## 2.4 Regras de negócio

| ID | Regra | Onde é garantida |
|---|---|---|
| RN01 | Valor > 0, máximo 2 casas decimais, até R$ 10.000.000,00 por lançamento | Value Objects `TransactionAmount` e `Money` (o validador do comando só delega a eles) |
| RN02 | Débito não pode levar o saldo abaixo de `-limite` | `Account.Register` (sob concorrência otimista) |
| RN03 | Conta bloqueada não movimenta | `Account.Register` |
| RN04 | Mesma chave + mesmo conteúdo → mesmo resultado; mesma chave + conteúdo diferente → conflito | `TransactionService` + unique index `(account_id, idempotency_key)` |
| RN05 | Um documento (CPF/CNPJ) possui uma única conta | Blind index HMAC único |
| RN06 | Lançamentos são imutáveis | Ausência de endpoints de alteração; tabela append-only |
| RN07 | Documento é CPF (11 dígitos) ou CNPJ (14 dígitos); nome do titular obrigatório, até 200 caracteres; limite entre 0 e R$ 1.000.000,00 | Value Objects `Document`, `HolderName`, `OverdraftLimit` |
| RN08 | Chave de idempotência obrigatória, até 100 caracteres, só letras, dígitos, `-`, `_`, `:` e `.` | Value Object `IdempotencyKey` |
| RN09 | Período do consolidado diário com início até o fim e no máximo 366 dias | Value Object `DateRange` |

## 2.5 Processos principais

### Registrar lançamento
```mermaid
sequenceDiagram
    autonumber
    actor C as Canal / Operador
    participant G as Gateway
    participant L as Lançamentos (API)
    participant DB as DB Lançamentos
    participant OP as Lançamentos (worker do outbox)
    participant MQ as RabbitMQ
    participant CO as Consolidado (worker consumidor)
    participant CDB as DB Consolidado

    C->>G: POST /accounts/{id}/transactions (JWT, Idempotency-Key)
    G->>L: encaminha (rate limit ok)
    L->>DB: busca chave de idempotência
    alt chave já usada
        L-->>C: 200 + Idempotency-Replayed: true (ou 409 se payload difere)
    else nova
        L->>DB: BEGIN#59; UPDATE account (version)#59; INSERT transaction#59; INSERT outbox#59; COMMIT
        L-->>C: 201 Created (saldo após)
    end
    loop a cada 500 ms
        OP->>DB: SELECT … FOR UPDATE SKIP LOCKED
        OP->>MQ: publish (confirm)
        OP->>DB: processed_at = now()
    end
    MQ->>CO: transaction.registered.v1
    CO->>CDB: BEGIN#59; INSERT inbox ON CONFLICT#59; INSERT ledger#59; UPSERT daily#59; COMMIT
    CO->>MQ: ack
```

### Consultar posição consolidada
`GET /api/v1/accounts/{id}/balance?at=2026-10-29T15:00:00Z` → soma dos consolidados diários anteriores + lançamentos do dia até T. Resposta inclui `lastEntryAt` para o cliente avaliar a defasagem. Quem responde é a API do Consolidado, que só lê o banco; a projeção é feita pelo worker.
