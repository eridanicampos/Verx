# Registro de Decisões Arquiteturais (ADR)

Formato baseado em Michael Nygard: contexto → decisão → alternativas → consequências. Uma decisão nunca é apagada: quando mudar, cria-se um novo ADR que a substitui (`Status: Substituído por ADR-XXXX`). Quando só parte de uma decisão muda, o ADR original continua aceito, ganha uma nota de revisão apontando para o ADR novo, e a coluna Status abaixo registra isso.

Cada ADR começa com um front matter YAML (`status`, `date`) no formato [MADR](https://adr.github.io/madr/), lido pelo Structurizr (`!adrs ../adr madr` em [`c4/workspace.dsl`](../c4/workspace.dsl)). Ao mudar o status no texto, atualize também o front matter (`accepted`, `superseded`, `deprecated`, `rejected`, `proposed`).

| # | Decisão | Status |
|---|---|---|
| [0001](0001-registro-de-decisoes.md) | Registrar decisões arquiteturais em ADRs versionados | Aceito |
| [0002](0002-microsservicos-lancamentos-e-consolidado.md) | Dois microsserviços de negócio (Lançamentos × Consolidado) com database-per-service | Aceito |
| [0003](0003-mensageria-rabbitmq.md) | RabbitMQ como broker de eventos (quorum queues, retry e DLQ) | Aceito |
| [0004](0004-contratos-sem-projeto-compartilhado.md) | Contratos de eventos sem projeto compartilhado (sem `CashFlow.Shared`) | Aceito; revisado parcialmente por ADR-0017 |
| [0005](0005-autenticacao-jwt-rs256-e-refresh-token.md) | JWT RS256 de curta duração + refresh token opaco rotativo | Aceito |
| [0006](0006-consistencia-eventual-e-projecao-comutativa.md) | Consistência eventual no consolidado com projeção comutativa | Aceito |
| [0007](0007-bibliotecas-e-licencas.md) | Somente bibliotecas com licença permissiva; versões fixadas | Aceito |
| [0008](0008-servico-de-identidade-proprio.md) | Serviço de identidade próprio e substituível por IdP gerenciado | Aceito |
| [0009](0009-azure-container-apps.md) | Azure Container Apps como plataforma de execução | Aceito |
| [0010](0010-runtime-dotnet-10-lts.md) | Runtime .NET 10 LTS (em vez de .NET 8) | Aceito |
| [0011](0011-postgresql.md) | PostgreSQL como banco relacional dos serviços | Aceito |
| [0012](0012-transactional-outbox-e-inbox.md) | Transactional Outbox no produtor e Inbox no consumidor | Aceito; complementado por ADR-0021 |
| [0013](0013-clean-architecture.md) | Clean Architecture com CQRS, Repository e Unit of Work | Aceito; revisado por ADR-0017, 0018, 0019 e 0021 |
| [0014](0014-api-gateway-e-protecao-de-borda.md) | API Gateway (YARP) + Front Door/WAF como proteção de borda | Aceito |
| [0015](0015-teste-de-carga-proprio.md) | Teste de carga próprio em modelo aberto (CashFlow.LoadTest) | Substituído por ADR-0016 |
| [0016](0016-teste-de-carga-com-k6.md) | Teste de carga com k6 (substitui o CashFlow.LoadTest) | Aceito |
| [0017](0017-chassi-tecnico-compartilhado.md) | Chassi técnico compartilhado (BuildingBlocks + ServiceDefaults), só com código técnico | Aceito |
| [0018](0018-minimal-apis-em-todos-os-servicos.md) | Minimal APIs em todos os serviços (saem os Controllers) | Aceito |
| [0019](0019-ddd-tatico.md) | DDD tático: agregados, Value Objects e validação no domínio | Aceito |
| [0020](0020-paginacao-por-cursor.md) | Paginação por cursor (keyset) nas listagens | Aceito |
| [0021](0021-workers-em-processos-separados.md) | Workers de mensageria em processos separados das APIs | Aceito |
| [0022](0022-aspire-apphost-para-desenvolvimento-local.md) | .NET Aspire AppHost para o desenvolvimento local (compose continua no CI) | Aceito |

## Por tema

| Tema | ADRs |
|---|---|
| Estrutura do sistema | [0002](0002-microsservicos-lancamentos-e-consolidado.md) · [0008](0008-servico-de-identidade-proprio.md) · [0014](0014-api-gateway-e-protecao-de-borda.md) · [0021](0021-workers-em-processos-separados.md) |
| Estrutura do código | [0013](0013-clean-architecture.md) · [0017](0017-chassi-tecnico-compartilhado.md) · [0018](0018-minimal-apis-em-todos-os-servicos.md) · [0019](0019-ddd-tatico.md) |
| Mensageria e consistência | [0003](0003-mensageria-rabbitmq.md) · [0004](0004-contratos-sem-projeto-compartilhado.md) · [0006](0006-consistencia-eventual-e-projecao-comutativa.md) · [0012](0012-transactional-outbox-e-inbox.md) |
| Contrato de API | [0020](0020-paginacao-por-cursor.md) · [0005](0005-autenticacao-jwt-rs256-e-refresh-token.md) |
| Plataforma e dados | [0009](0009-azure-container-apps.md) · [0010](0010-runtime-dotnet-10-lts.md) · [0011](0011-postgresql.md) |
| Governança, testes e ambiente | [0001](0001-registro-de-decisoes.md) · [0007](0007-bibliotecas-e-licencas.md) · [0016](0016-teste-de-carga-com-k6.md) · [0022](0022-aspire-apphost-para-desenvolvimento-local.md) |
