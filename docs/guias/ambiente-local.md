# Ambiente local

Como instalar as ferramentas, gerar os segredos e rodar o CashFlow na sua máquina. Para chamar a API depois que ela estiver no ar, veja [Usando a API](usando-a-api.md).

## Qual modo usar

| Modo | Quando usar | O que roda no Docker | O que roda na máquina |
|---|---|---|---|
| **A. Docker Compose** | Ver a solução como ela é implantada, demonstração, teste de carga, CI | Toda a stack | Nada |
| **B. .NET Aspire** | Programar e depurar no dia a dia | PostgreSQL, RabbitMQ e o front | APIs, workers e Gateway, com dashboard de logs e traces |
| **C. Depuração manual na IDE** | Depurar com os mesmos segredos e dados do compose | Só PostgreSQL e RabbitMQ | APIs, workers e Gateway |

A diferença entre A e B, e por que os dois existem, está no [ADR-0022](../adr/0022-aspire-apphost-para-desenvolvimento-local.md).

Todos os comandos rodam na **raiz do repositório** (a pasta que tem o `docker-compose.yml`).

## 0. Pré-requisitos

| Ferramenta | Modo A | Modo B | Modo C |
|---|:---:|:---:|:---:|
| Docker Desktop (com WSL 2) | ✅ | ✅ | ✅ |
| Git | ✅ | ✅ | ✅ |
| .NET SDK 10.0 | só para testes | ✅ | ✅ |
| Visual Studio 2026 (workload *ASP.NET e desenvolvimento web*) ou VS Code + C# Dev Kit | — | opcional | ✅ |
| PowerShell (Windows) **ou** bash + openssl (Linux/macOS/WSL) | ✅ | — | ✅ |

Para conferir o que já está instalado:

```powershell
git --version
docker --version
docker compose version
dotnet --list-sdks      # deve listar uma versão 10.0.x
```

### Opção 1 — Instalar pelo PowerShell (winget)

O `winget` já vem no Windows 10/11. Abra o **PowerShell como Administrador** e rode só as linhas do que estiver faltando:

```powershell
# WSL 2 (necessário para o Docker Desktop). Reinicie o computador depois.
wsl --install

# Git
winget install -e --id Git.Git

# Docker Desktop
winget install -e --id Docker.DockerDesktop

# .NET SDK 10
winget install -e --id Microsoft.DotNet.SDK.10

# Visual Studio 2026 Community já com o workload de ASP.NET/web
winget install -e --id Microsoft.VisualStudio.Community --override "--passive --wait --add Microsoft.VisualStudio.Workload.NetWeb --includeRecommended"

# (alternativa ao Visual Studio) VS Code + extensão C# Dev Kit
winget install -e --id Microsoft.VisualStudioCode
code --install-extension ms-dotnettools.csdevkit
```

Depois de instalar: **feche e reabra o terminal** (para atualizar o PATH), abra o **Docker Desktop** uma vez e espere aparecer *Engine running*.

### Opção 2 — Baixar pelo site

| Ferramenta | Download | Observação |
|---|---|---|
| WSL 2 | https://learn.microsoft.com/windows/wsl/install | Ou rode `wsl --install` como Administrador |
| Git | https://git-scm.com/download/win | Instalação padrão |
| Docker Desktop | https://www.docker.com/products/docker-desktop/ | Marque *Use WSL 2 instead of Hyper-V* |
| .NET SDK 10 | https://dotnet.microsoft.com/download/dotnet/10.0 | Baixe o **SDK** (não só o Runtime), Windows x64 |
| Visual Studio 2026 | https://visualstudio.microsoft.com/downloads/ | No instalador, marque o workload **ASP.NET e desenvolvimento web** |
| VS Code (alternativa) | https://code.visualstudio.com/ | Instale a extensão **C# Dev Kit** |

### Obter o código

```powershell
git clone <url-do-repositorio> CashFlow
cd CashFlow
```

## 1. Gerar os segredos locais (modos A e C)

Nenhuma credencial é versionada. O script gera senhas aleatórias, chaves AES-256, a chave RSA de assinatura dos tokens e as connection strings em `secrets/` (ignorado pelo git), com uma pasta por serviço e por worker:

```powershell
# Windows (PowerShell nativo 5.1 ou PowerShell 7)
powershell -ExecutionPolicy Bypass -File .\scripts\generate-secrets.ps1
```
```bash
# Linux / macOS / WSL
./scripts/generate-secrets.sh
```

Rode uma vez só. Rodar de novo com `-Force` gera senhas novas e invalida os dados que já estão nos volumes do Docker; nesse caso, apague os volumes com `docker compose down -v`.

O modo B (Aspire) não usa esses arquivos: o AppHost gera os próprios segredos de desenvolvimento.

## 2A. Docker Compose (toda a stack)

Com o Docker Desktop aberto:

```powershell
docker compose up -d --build --wait
```

A primeira subida demora alguns minutos (build das imagens). Para acompanhar ou parar:

```powershell
docker compose ps                 # status dos containers
docker compose logs -f gateway    # logs de um serviço
docker compose down               # para tudo (mantém os dados)
docker compose down -v            # para tudo e apaga os dados
```

Containers que sobem: `postgres`, `rabbitmq`, `identity`, `transactions`, `transactions-worker`, `consolidation`, `consolidation-worker`, `gateway` e `web`. Cada worker sobe depois da API do mesmo serviço, que é quem aplica as migrations.

| Serviço | URL |
|---|---|
| Console Web | http://localhost:8080 |
| API (Gateway) | http://localhost:8000 |
| RabbitMQ Management | http://localhost:15672 (usuário `cashflow`, senha em `secrets/infra/rabbitmq.conf`) |
| Jaeger (opcional) | `docker compose --profile observability up -d` → http://localhost:16686 |

Usuários criados na primeira subida (senhas geradas no passo 1):

| Usuário | Perfil | Escopos | Senha |
|---|---|---|---|
| `operador` | operator | `transactions:write` `transactions:read` `balances:read` | `secrets/identity/Identity__SeedUsers__0__Password` |
| `analista` | analyst | `transactions:read` `balances:read` | `secrets/identity/Identity__SeedUsers__1__Password` |

## 2B. .NET Aspire

```bash
dotnet run --project src/Aspire/CashFlow.AppHost
```

Sobe PostgreSQL, RabbitMQ, as três APIs, os dois workers, o Gateway (http://localhost:5000) e o front, e abre o dashboard do Aspire em http://localhost:15200. Pré-requisitos, segredos gerados, variáveis injetadas e a comparação com o compose estão em [`src/Aspire/README.md`](../../src/Aspire/README.md).

## 2C. Depuração manual na IDE

As APIs e os workers rodam no Visual Studio (com breakpoints) e só a infraestrutura fica no Docker, usando os segredos do passo 1.

**1. Gerar os segredos de desenvolvimento** (uma vez, e de novo sempre que regenerar `secrets/`). O script copia `secrets/` para `secrets/dev/` trocando os hosts `postgres`/`rabbitmq` por `localhost`:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\derive-dev-secrets.ps1
```

**2. Subir só o PostgreSQL e o RabbitMQ:**

```powershell
docker compose up -d --wait postgres rabbitmq
```

> Os containers das APIs, dos workers e do Gateway precisam ficar **parados**. Se rodarem junto com o Visual Studio, os workers do Docker e os da IDE disputam a mesma fila e o mesmo outbox. Se a stack completa estiver no ar: `docker compose stop identity transactions transactions-worker consolidation consolidation-worker gateway web`.

**3. Abrir e rodar no Visual Studio:**

1. Abra `CashFlow.slnx`.
2. Na barra de ferramentas, ao lado do botão ▶, escolha o perfil **"Todos os serviços (debug local)"** (definido em `CashFlow.slnLaunch`). Se ele não aparecer, feche e reabra a solução.
3. Coloque os breakpoints e aperte **F5**. Sobem juntos as três APIs, os dois workers e o Gateway, cada um na sua janela de console.

Para depurar um projeto só, escolha-o como projeto de inicialização. Os outros podem rodar fora do debug:

```powershell
dotnet run --project src/API/CashFlow.Identity.Api
```

| Serviço | URL |
|---|---|
| API (Gateway) | http://localhost:5000 |
| Transactions (API) | http://localhost:5001 — documentação em `/scalar`, OpenAPI em `/openapi/v1.json` |
| Consolidation (API) | http://localhost:5002 — documentação em `/scalar`, OpenAPI em `/openapi/v1.json` |
| Identity | http://localhost:5003 |
| Transactions Worker (outbox) | http://localhost:5011 — só `/health/live` e `/health/ready` |
| Consolidation Worker (consumidor) | http://localhost:5012 — só `/health/live` e `/health/ready` |
| RabbitMQ Management | http://localhost:15672 |

No ambiente `Development` as APIs aplicam as migrations sozinhas na subida; os workers não migram o banco, por isso, em um banco novo, a API do serviço precisa ter subido (e criado o esquema) para o worker funcionar.

**Com VS Code:** abra a pasta, vá em *Run and Debug*, escolha *C#: Launch Startup Project* e rode cada projeto pelo perfil do seu `launchSettings.json`.

**Front-end (web) junto com o debug:** o container `web` do Compose encaminha `/api`, `/auth` e `/.well-known` para o container `gateway`, que fica parado neste modo. Use o mesmo nginx com o [`nginx.dev.conf`](../../src/Web/cashflow-web/nginx.dev.conf), que aponta para o Gateway da IDE (`host.docker.internal:5000`). Com as APIs rodando, execute na raiz do repositório:

```powershell
docker run --rm --name cashflow-web-dev -p 8080:8080 `
  -v "${PWD}/src/Web/cashflow-web/public:/usr/share/nginx/html:ro" `
  -v "${PWD}/src/Web/cashflow-web/nginx.dev.conf:/etc/nginx/conf.d/default.conf:ro" `
  nginxinc/nginx-unprivileged:1.29-alpine
```

Abra http://localhost:8080. A pasta `public/` é montada direto no container: alterou `app.js`, `index.html` ou `styles.css`, basta recarregar a página, sem rebuild. Para parar, `Ctrl+C` (ou `docker stop cashflow-web-dev`). Se a porta 8080 estiver ocupada, pare o container `web` do Compose: `docker compose stop web`.

## Sem Docker nenhum

Com PostgreSQL e RabbitMQ instalados na máquina, crie os bancos e usuários conforme [`deploy/postgres/init-databases.sh`](../../deploy/postgres/init-databases.sh) (as senhas estão em `secrets/infra/`), gere `secrets/dev` com `derive-dev-secrets.ps1` e siga o modo 2C a partir do passo 3.

## Problemas comuns

| Sintoma | Causa / solução |
|---|---|
| `no configuration file provided: not found` | O comando foi rodado fora da raiz do repositório (o PowerShell como Administrador abre em `C:\WINDOWS\system32`). Faça `cd` até a pasta do projeto, onde fica o `docker-compose.yml` |
| `ConnectionStrings:... não configurada` | Modo C sem `secrets/dev`: rode `derive-dev-secrets.ps1` |
| Erro de conexão em `localhost:5432` ou `5672` | Infra não subiu: `docker compose up -d --wait postgres rabbitmq` |
| `address already in use` nas portas 5000–5003, 5011 ou 5012 | Já existe uma instância rodando; pare-a (ou feche o console antigo) |
| Senha do Postgres recusada | `secrets/` foi regenerado depois de criar o volume: `docker compose down -v` e suba de novo |
| Lançamento registrado, mas o consolidado não atualiza | Algum worker não está rodando. O outbox (`transactions-worker`) publica os eventos e o consumidor (`consolidation-worker`) projeta o saldo; confira `/health/ready` dos dois |
