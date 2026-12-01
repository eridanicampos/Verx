/*
 * Modelo C4 formal do CashFlow (Structurizr DSL).
 * Visualizar: docker compose -f docs/c4/docker-compose.yml up  ->  http://localhost:8081
 * (monta ../arquitetura e ../adr ao lado do workspace e sobe o mermaid.ink local usado pelos diagramas da documentação)
 *
 * Legibilidade dos diagramas:
 *  - no máximo uma relação entre dois elementos (descrições consolidadas), para não gerar setas paralelas sobrepostas;
 *  - toda seta aponta de quem inicia a chamada para quem é chamado (inclusive worker -> broker no consumo): com um
 *    sentido só, o layout em camadas coloca os workers entre as APIs e o broker entre os bancos, sem cruzamentos;
 *  - autoLayout com direção e separações explícitas (rankSeparation / nodeSeparation), para dar espaço aos rótulos;
 *  - a visão de containers mostra o fluxo principal; a busca de JWKS (APIs -> Identidade), que cruzaria esse fluxo,
 *    fica na visão "C2-Autenticacao".
 */
workspace "CashFlow" "Registro de lançamentos e posição consolidada de saldo — banco digital" {

    !identifiers hierarchical

    configuration {
        scope softwaresystem
    }

    model {
        operador = person "Operador de Back-office" "Registra créditos/débitos e abre contas."
        analista = person "Analista / Gestor" "Consulta saldos consolidados e relatórios diários."
        canais = softwareSystem "Canais Digitais do Banco" "App/Internet Banking e integrações que originam movimentações." "Externo"
        siem = softwareSystem "SIEM / Observabilidade Corporativa" "Recebe logs, métricas e traces (OTLP)." "Externo"
        reguladores = softwareSystem "Contabilidade / Relatórios Regulatórios" "Consome posições consolidadas." "Externo"

        cashflow = softwareSystem "CashFlow" "Registra movimentações financeiras e fornece a posição consolidada de saldo ao longo do tempo." {
            !docs ../arquitetura
            // Formato MADR: status/data vêm do front matter YAML de cada ADR
            !adrs ../adr madr

            web = container "Console Web" "SPA de operação (HTML/JS) servida por Nginx; access token só em memória." "Nginx + JavaScript" "Web"
            edge = container "Front Door + WAF" "TLS, OWASP DRS 2.1, Bot Manager, rate limit por IP, geo-filtro." "Azure Front Door Premium" "Infra"
            gateway = container "API Gateway" "Roteamento, rate limiting por cliente, CORS, limites de payload, trava de origem." "ASP.NET Core 10 + YARP"

            identity = container "Serviço de Identidade" "Autenticação, emissão de JWT RS256, refresh token rotativo, JWKS." "ASP.NET Core 10 (Minimal APIs)"
            identityDb = container "Banco Identidade" "Usuários (hash PBKDF2) e refresh tokens (hash SHA-256)." "PostgreSQL 17" "Database"

            transactions = container "API de Lançamentos" "Fonte da verdade: contas e lançamentos; invariante de saldo; grava o evento no outbox. Não acessa o broker." "ASP.NET Core 10 (Minimal APIs)"
            transactionsDb = container "Banco Lançamentos" "Contas (PII criptografada), lançamentos append-only, outbox." "PostgreSQL 17" "Database"
            transactionsWorker = container "Worker de Lançamentos" "OutboxProcessor: lê o outbox (FOR UPDATE SKIP LOCKED) e publica com publisher confirms. Sem API; só health." "ASP.NET Core 10 (host de worker)" "Worker"

            broker = container "Broker de Eventos" "Exchange topic, filas quorum, retry com TTL e DLQ." "RabbitMQ 4.1" "Queue"

            consolidationWorker = container "Worker do Consolidado" "Consome eventos (Inbox idempotente) e projeta lançamentos e saldos diários. Sem API; só health." "ASP.NET Core 10 (host de worker)" "Worker"
            consolidationDb = container "Banco Consolidado" "Inbox, lançamentos projetados e consolidados diários." "PostgreSQL 17" "Database"
            consolidation = container "API do Consolidado" "Responde saldo em qualquer instante e o consolidado diário. Somente leitura; não acessa o broker." "ASP.NET Core 10 (Minimal APIs)"
        }

        // Pessoas e sistemas externos
        operador -> cashflow.web "Usa" "HTTPS"
        analista -> cashflow.web "Usa" "HTTPS"
        canais -> cashflow.edge "Registra lançamentos e consulta saldo" "HTTPS + JWT"
        reguladores -> cashflow.edge "Consulta consolidados" "HTTPS + JWT"
        cashflow -> siem "Exporta telemetria" "OTLP"

        // Borda
        cashflow.web -> cashflow.edge "Chamadas de API (same-origin)" "HTTPS"
        cashflow.edge -> cashflow.gateway "Encaminha tráfego inspecionado" "HTTPS + X-Azure-FDID"
        cashflow.gateway -> cashflow.identity "/auth, /.well-known" "HTTP"
        cashflow.gateway -> cashflow.transactions "/api/v1/accounts, /transactions" "HTTP"
        cashflow.gateway -> cashflow.consolidation "/balance, /daily-balances" "HTTP"

        // Validação de token (só na visão C2-Autenticacao)
        jwksLancamentos = cashflow.transactions -> cashflow.identity "Obtém JWKS (chave pública, em cache)" "HTTP"
        jwksConsolidado = cashflow.consolidation -> cashflow.identity "Obtém JWKS (chave pública, em cache)" "HTTP"

        // Dados e mensageria: uma relação por par de elementos
        cashflow.identity -> cashflow.identityDb "Lê e grava" "TCP/TLS"
        cashflow.transactions -> cashflow.transactionsDb "Grava lançamento + outbox na mesma transação" "TCP/TLS"
        cashflow.transactionsWorker -> cashflow.transactionsDb "Lê e marca o outbox" "TCP/TLS"
        cashflow.transactionsWorker -> cashflow.broker "Publica eventos (publisher confirms)" "AMQP"
        cashflow.consolidationWorker -> cashflow.broker "Consome eventos (ack manual)" "AMQP"
        cashflow.consolidationWorker -> cashflow.consolidationDb "Grava inbox + projeção na mesma transação" "TCP/TLS"
        cashflow.consolidation -> cashflow.consolidationDb "Lê saldos" "TCP/TLS"
    }

    views {
        // Blocos ```mermaid da documentação viram imagens geradas pelo mermaid.ink local (docker-compose.yml)
        properties {
            "mermaid.url" "http://localhost:3000"
            "mermaid.format" "svg"
        }

        systemContext cashflow "C1-Contexto" "Quem usa o CashFlow e com quais sistemas ele se relaciona." {
            include *
            autoLayout tb 300 250
        }

        container cashflow "C2-Containers" "Fluxo principal: borda, APIs, workers, broker e bancos. A busca de JWKS está na visão C2-Autenticacao." {
            include *
            exclude jwksLancamentos
            exclude jwksConsolidado
            autoLayout lr 450 150
        }

        container cashflow "C2-Mensageria" "Caminho assíncrono do lançamento até o consolidado: as APIs não acessam o broker." {
            include cashflow.transactions cashflow.transactionsDb cashflow.transactionsWorker cashflow.broker cashflow.consolidationWorker cashflow.consolidationDb cashflow.consolidation
            exclude jwksLancamentos
            exclude jwksConsolidado
            autoLayout lr 350 150
        }

        container cashflow "C2-Autenticacao" "Emissão e validação de tokens: as APIs validam o JWT localmente com a chave pública (JWKS) do serviço de Identidade." {
            include cashflow.gateway cashflow.identity cashflow.identityDb cashflow.transactions cashflow.consolidation
            autoLayout tb 300 250
        }

        styles {
            element "Person" {
                shape Person
                background #0b5cad
                color #ffffff
            }
            element "Software System" {
                background #1168bd
                color #ffffff
            }
            element "Externo" {
                background #8a8a8a
            }
            element "Container" {
                background #438dd5
                color #ffffff
            }
            element "Worker" {
                shape Hexagon
                background #2f6f9f
            }
            element "Database" {
                shape Cylinder
            }
            element "Queue" {
                shape Pipe
            }
            element "Web" {
                shape WebBrowser
            }
            element "Infra" {
                background #5a6b7d
            }
        }
    }

    !plugin com.structurizr.dsl.plugin.documentation.Mermaid
}
