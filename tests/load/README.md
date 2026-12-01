# Teste de carga (k6)

Scripts [k6](https://k6.io) que comprovam o requisito de volumetria (consolidado com 50 req/s e no máximo 5% de perda) e a consistência entre Lançamentos e Consolidado sob carga. Decisão em [ADR-0016](../../docs/adr/0016-teste-de-carga-com-k6.md).

## Como rodar

Pré-requisitos: Docker e a stack do `docker-compose.yml` no ar (`docker compose up -d --build --wait`). O k6 roda pela imagem oficial, na rede do compose, contra o Gateway; não é preciso instalar nada.

```bash
bash tests/load/run.sh mixed          # leitura do consolidado + escrita de lançamentos
bash tests/load/run.sh consolidated   # só leitura (padrão)
bash tests/load/run.sh transactions   # só escrita
```

No Windows, use o Git Bash ou o WSL. Parâmetros vão por variável de ambiente:

```bash
READ_RPS=50 WRITE_RPS=20 DURATION=60 MAX_ERROR_RATE=0.05 P95_MS=500 bash tests/load/run.sh mixed
```

O script termina com código diferente de zero se algum critério for reprovado (99 quando é um threshold do k6) e grava o relatório em `loadtest-results/loadtest-<cenário>-<data>.md` e `.json`.

## Cenários

| Cenário | Carga | Verificação de consistência |
|---|---|---|
| `consolidated` | `GET /api/v1/accounts/{id}/balance` a `READ_RPS` | não se aplica |
| `transactions` | `POST /api/v1/accounts/{id}/transactions` a `WRITE_RPS` | sim |
| `mixed` | os dois ao mesmo tempo | sim |

Como funciona:

- **Modelo aberto.** Os cenários usam o executor `constant-arrival-rate`: as requisições partem no ritmo alvo mesmo que as respostas atrasem, o que evita *coordinated omission*. O que o gerador não conseguir disparar aparece em "Não disparadas" e conta como perda.
- **`setup()`** autentica, abre as contas e faz um crédito inicial em cada uma. Antes da medição há um aquecimento de leituras que não entra nos critérios.
- **Critérios (`thresholds`)** por operação: taxa de erro até `MAX_ERROR_RATE`, p95 até `P95_MS` e iterações não disparadas até `MAX_ERROR_RATE` do planejado.
- **`teardown()`** espera o consolidado convergir e confere, conta a conta, saldo consolidado = saldo transacional = soma do extrato, sem lançamento repetido. O relatório ainda compara o total de lançamentos que o cliente viu confirmados (201) com o extrato; essa comparação entre métricas não cabe em um threshold, por isso o `run.sh` também reprova quando o relatório vem com `"approved": false`.
- **Rate limiting e token.** O Gateway limita 100 req/s por IP (rajada de 200) e todo o tráfego do k6 sai de um IP só: acima disso o teste mede o limitador (respostas 429), não a capacidade. O login é limitado a 10 por minuto por IP e o access token dura 10 minutos; cada VU começa com o token do `setup()` e renova o seu depois de metade da validade, em instantes escalonados, de modo que execuções longas não estouram o limite de login.

## Parâmetros

| Variável | Padrão | Descrição |
|---|---|---|
| `SCENARIO` | `consolidated` | Cenário (ou primeiro argumento do `run.sh`) |
| `BASE_URL` | `http://gateway:8080` no `run.sh` | URL do Gateway vista de dentro do container do k6 |
| `CASHFLOW_USERNAME` | `operador` | Usuário com escopo de escrita |
| `CASHFLOW_PASSWORD` | — | Senha; se ausente, o `run.sh` monta o arquivo de `LOADTEST_PASSWORD_FILE` |
| `LOADTEST_PASSWORD_FILE` | `secrets/identity/Identity__SeedUsers__0__Password` | Arquivo com a senha (só `run.sh`) |
| `READ_RPS` / `WRITE_RPS` | `50` / `20` | Taxa de chegada de leituras e de escritas |
| `DURATION` | `60` | Duração da medição, em segundos |
| `WARMUP` | `5` | Aquecimento, em segundos (`0` desliga) |
| `ACCOUNTS` | `20` | Contas criadas para o teste |
| `MAX_ERROR_RATE` | `0.05` | Taxa máxima de erro e de perda |
| `P95_MS` | `500` | Limite do p95, em milissegundos |
| `MAX_VUS` | `500` | Teto de requisições em andamento por cenário |
| `CONVERGENCE_TIMEOUT` | `30` | Tempo máximo, em segundos, para o consolidado convergir |
| `K6_NETWORK` | `cashflow_frontend` | Rede Docker em que o k6 entra (só `run.sh`) |
| `K6_IMAGE` | `grafana/k6:2.4.0` | Imagem do k6 (só `run.sh`) |
| `LOADTEST_RESULTS` | `loadtest-results/` | Diretório dos relatórios (só `run.sh`) |

A senha nunca vai na linha de comando: entra no container por arquivo montado ou por variável de ambiente já definida no shell, que o `run.sh` repassa só pelo nome.

Para outro alvo, informe `K6_NETWORK` e `BASE_URL` (a URL precisa ser alcançável de dentro do container do k6) e a senha do usuário desse ambiente.

## Arquivos

| Arquivo | Conteúdo |
|---|---|
| `cashflow.js` | Cenários, thresholds, `setup`, `teardown` e `handleSummary` |
| `lib/config.js` | Leitura e validação dos parâmetros |
| `lib/api.js` | Chamadas HTTP e renovação de token por VU |
| `lib/consistency.js` | Verificação de consistência |
| `lib/metrics.js` | Métricas próprias (status HTTP, confirmações, consistência) |
| `lib/report.js` | Relatório Markdown e JSON |
| `run.sh` | Execução pela imagem Docker do k6 |
