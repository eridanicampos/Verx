# C4 — Nível 1: Contexto do Sistema

Visão de quem usa o CashFlow e com quais sistemas ele se relaciona. Fonte formal: [`workspace.dsl`](workspace.dsl) (visão `C1-Contexto`).

```mermaid
flowchart TB
    operador(["Operador de Back-office<br/>registra créditos/débitos e abre contas"])
    analista(["Analista / Gestor<br/>consulta saldos e relatórios diários"])
    canais["Canais Digitais do Banco<br/>app, internet banking, integrações"]
    contab["Contabilidade e Relatórios Regulatórios<br/>consomem posições consolidadas"]

    cashflow["<b>CashFlow</b><br/>registra movimentações e fornece a posição<br/>consolidada de saldo em qualquer instante"]

    siem["SIEM / Observabilidade<br/>logs, métricas e traces"]

    operador -->|"usa o Console Web · HTTPS"| cashflow
    analista -->|"consulta saldos · HTTPS"| cashflow
    canais -->|"registra lançamentos · HTTPS + JWT + Idempotency-Key"| cashflow
    contab -->|"consulta consolidados · HTTPS + JWT"| cashflow
    cashflow -->|"exporta telemetria · OTLP"| siem

    classDef pessoa fill:#0b5cad,stroke:#083f77,color:#ffffff
    classDef sistema fill:#1168bd,stroke:#0b4884,color:#ffffff
    classDef externo fill:#8a8a8a,stroke:#5f5f5f,color:#ffffff
    class operador,analista pessoa
    class cashflow sistema
    class canais,contab,siem externo
```

O diagrama é um `flowchart` em camadas, e não o tipo `C4Context` do Mermaid: este último distribui os elementos em grade, sem considerar as relações, e as setas acabam passando por cima das caixas e umas das outras.

| Elemento | Responsabilidade | Interação |
|---|---|---|
| Operador | Opera contas e lançamentos manuais | Console Web (UI) |
| Analista / Gestor | Acompanha saldos e consolidado diário | Console Web (UI) |
| Canais Digitais | Originam a maior parte das movimentações | API REST via Front Door/Gateway |
| Contabilidade / Regulatório | Consomem posições consolidadas | API REST (somente leitura) |
| SIEM / Observabilidade | Monitoramento, auditoria e alertas | OTLP / Log Analytics |
