# Orquestração local com .NET Aspire

`CashFlow.AppHost` sobe o ambiente de desenvolvimento inteiro com um comando e abre o dashboard do Aspire (recursos, logs, traces e métricas). Versão: **Aspire 17.0.0** (.NET 10).

| Recurso | O que é |
|---|---|
| `postgres` | PostgreSQL em container, com os bancos `cashflow_identity`, `cashflow_transactions` e `cashflow_consolidation` |
| `rabbitmq` | RabbitMQ em container, com o plugin de management |
| `identity`, `transactions`, `consolidation` | As três APIs, como processos .NET |
| `transactions-worker`, `consolidation-worker` | Outbox e consumidor; sobem depois da API do mesmo serviço (que aplica as migrations) e do broker |
| `gateway` | Gateway YARP em `http://localhost:5000` |
| `web` | Front estático (nginx em container, com `nginx.dev.conf`), em porta dinâmica mostrada no dashboard |

## Como rodar

Pré-requisitos: SDK do .NET 10 e Docker em execução. O Aspire 17 exige o bundle do Aspire CLI (dashboard e DCP): se o comando `aspire` não estiver instalado ([get.aspire.dev](https://get.aspire.dev)), o próprio build baixa o pacote `Aspire.Cli` da mesma versão e extrai o bundle em `~/.aspire`.

```bash
dotnet run --project src/Aspire/CashFlow.AppHost
```

O console mostra a URL de login do dashboard (`http://localhost:15200`). Na primeira execução o Aspire CLI pede para confiar no certificado HTTPS de desenvolvimento. Para rodar sem esse passo, só com HTTP, execute o AppHost diretamente:

```bash
ASPIRE_SUPPRESS_CLI_RUN_HOOK=true dotnet run --project src/Aspire/CashFlow.AppHost
```

`Ctrl+C` encerra os serviços e remove os containers. Os dados são descartados a cada execução.

## Configuração e segredos

O AppHost injeta nos serviços, por variável de ambiente, as mesmas chaves que o docker-compose entrega por arquivo: `ConnectionStrings:*`, `RabbitMq:*`, `Auth:Authority`, `Jwt:PublicBaseUrl`, `Pii:*`, `Identity:SeedUsers:*:Password` e os destinos `ReverseProxy:Clusters:*` do Gateway. Os perfis de `launchSettings.json` dos serviços não são usados, para que `secrets/dev` não se sobreponha a esses valores.

Nenhum segredo é versionado. As senhas dos usuários `operador` e `analista`, as chaves de PII e as senhas do PostgreSQL e do RabbitMQ são geradas na primeira execução e guardadas fora do repositório, no armazenamento de segredos do AppHost (`~/.aspire/secrets/<UserSecretsId>/Development.json`); também aparecem no dashboard, nos parâmetros e nas variáveis de cada recurso. A chave de assinatura dos tokens é efêmera (`Jwt:AllowEphemeralKey` em Development): reiniciar o Identity invalida os tokens emitidos.

Os serviços enviam logs, traces e métricas ao dashboard pela variável padrão `OTEL_EXPORTER_OTLP_ENDPOINT`, que o Aspire define; fora do Aspire continua valendo `OpenTelemetry:OtlpEndpoint`.

## Aspire ou docker-compose?

| | Aspire (`CashFlow.AppHost`) | `docker-compose.yml` |
|---|---|---|
| Para quê | Desenvolver e depurar no dia a dia | CI, teste de carga e demonstração do ambiente como ele é implantado |
| Serviços .NET | Processos locais, compilados do código-fonte, com depuração pela IDE | Imagens Docker endurecidas (não-root, somente leitura, limites de recurso) |
| Segredos | Gerados pelo Aspire, por variável de ambiente | Arquivos em `secrets/` (`scripts/generate-secrets.*`), como Docker secrets |
| Banco | Um superusuário para os três bancos, sem volume | Usuário de menor privilégio por serviço, com volume |
| Observabilidade | Dashboard do Aspire já ligado | Jaeger opcional (perfil `observability`) |

Use o Aspire para programar; use o compose para validar empacotamento, healthchecks dos containers, privilégios de banco e para rodar [`tests/load`](../../tests/load/README.md).
