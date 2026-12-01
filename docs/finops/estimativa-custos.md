# Estimativa de custos de nuvem (FinOps)

> Gerado por `infra/finops/estimate.py` a partir de `infra/finops/cost-model.csv`. Preços de lista pay-as-you-go da região **Brazil South** (referência out/2026), sem impostos. Validar no Azure Pricing Calculator antes de compor orçamento — o modelo existe para tornar as premissas explícitas e auditáveis.

## Resumo mensal

| Ambiente | Custo mensal (USD) | Custo mensal (BRL ref.) | Custo anual (USD) | Orçamento no Terraform |
|---|---:|---:|---:|---:|
| prod | US$ 2.284,08 | R$ 12.334 | US$ 27.408,98 | US$ 2.600,00 |
| dev | US$ 741,16 | R$ 4.002 | US$ 8.893,96 | US$ 700,00 |
| **Total** | **US$ 3.025,25** | **R$ 16.336** | **US$ 36.302,94** | |

O orçamento (`azurerm_consumption_budget_resource_group`) dispara alertas em 80% (real) e 100% (previsto). Folga do orçamento sobre a estimativa:

- **prod:** +13,8%.
- **dev:** -5,6% — **a estimativa está acima do orçamento definido no Terraform** (faltam US$ 41,16/mês). Rever `monthly_budget_usd` do ambiente ou aplicar as otimizações mapeadas abaixo.

Os dois workers de mensageria (outbox e consumidor, ADR-0021) entram na conta: em prod são 4 réplicas de 0,5 vCPU/1 GiB; em dev são 2 réplicas sempre ligadas, porque o worker do outbox faz polling e o consumidor mantém no mínimo 1 réplica para declarar a fila que o KEDA observa.

## Detalhamento — prod

| Categoria | Serviço | Item | SKU | Quantidade | Unidade | Preço unit. (USD) | Mensal (USD) | % |
|---|---|---|---|---:|---|---:|---:|---:|
| Computação | Container Apps | vCPU ativa (identity 2×0.5; transactions 2×1; transactions-worker 2×0.5; consolidation 2×1; consolidation-worker 2×0.5; gateway 2×0.5; web 2×0.25; rabbitmq 1×1) | Consumption | 24.966.000 | vCPU-s | 0,0000336 | US$ 838,86 | 36,7% |
| Dados | PostgreSQL Flexible Server | Computação GP 2 vCores (primário + standby HA zona redundante) | GP_Standard_D2ds_v5 | 2 | instância-mês | 190 | US$ 380,00 | 16,6% |
| Borda | Azure Front Door | Perfil Premium (base) | Premium_AzureFrontDoor | 1 | mês | 330 | US$ 330,00 | 14,4% |
| Observabilidade | Log Analytics + Application Insights | Ingestão de logs/traces | PerGB2018 | 85 | GB | 3,45 | US$ 293,25 | 12,8% |
| Computação | Container Apps | Memória ativa | Consumption | 49.932.000 | GiB-s | 0,0000042 | US$ 209,71 | 9,2% |
| Borda | Azure Front Door | Requisições | Premium | 5.200 | 10 mil req | 0,0125 | US$ 65,00 | 2,8% |
| Dados | PostgreSQL Flexible Server | Armazenamento SSD P10 (primário + standby) | 128 GiB | 256 | GB-mês | 0,17 | US$ 43,52 | 1,9% |
| Dados | PostgreSQL Flexible Server | Backup geo-redundante (PITR 35 dias) | GRS | 128 | GB-mês | 0,2 | US$ 25,60 | 1,1% |
| Observabilidade | Log Analytics | Retenção além de 31 dias (até 90) | PerGB2018 | 180 | GB-mês | 0,12 | US$ 21,60 | 0,9% |
| Computação | Container Apps | Requisições HTTP | Consumption | 50 | milhão req | 0,4 | US$ 20,00 | 0,9% |
| Plataforma | Container Registry | Registro de imagens | Standard | 1 | mês | 20 | US$ 20,00 | 0,9% |
| Borda | Azure Front Door | Transferência de dados (saída) | Zona América do Sul | 110 | GB | 0,18 | US$ 19,80 | 0,9% |
| Segurança | Defender for Cloud (recomendado) | Defender for open-source relational DBs | Plano por instância | 1 | instância-mês | 15 | US$ 15,00 | 0,7% |
| Mensageria | Storage Account (Azure Files) | Volume persistente RabbitMQ | ZRS 20 GiB | 20 | GB-mês | 0,24 | US$ 4,80 | 0,2% |
| Segurança | Key Vault | Operações de segredo | Standard | 150 | 10 mil operações | 0,03 | US$ 4,50 | 0,2% |
| Computação | Container Apps | Franquia gratuita mensal (vCPU + memória) | Consumption | 1 | mês | -7,56 | US$ -7,56 | -0,3% |

| Categoria | Mensal (USD) | % |
|---|---:|---:|
| Computação | US$ 1.061,01 | 46,5% |
| Dados | US$ 449,12 | 19,7% |
| Borda | US$ 414,80 | 18,2% |
| Observabilidade | US$ 314,85 | 13,8% |
| Plataforma | US$ 20,00 | 0,9% |
| Segurança | US$ 19,50 | 0,9% |
| Mensageria | US$ 4,80 | 0,2% |

## Detalhamento — dev

| Categoria | Serviço | Item | SKU | Quantidade | Unidade | Preço unit. (USD) | Mensal (USD) | % |
|---|---|---|---|---:|---|---:|---:|---:|
| Borda | Azure Front Door | Perfil Premium (base) | Premium_AzureFrontDoor | 1 | mês | 330 | US$ 330,00 | 44,5% |
| Computação | Container Apps | vCPU RabbitMQ (sempre ativo) | Consumption | 2.628.000 | vCPU-s | 0,0000336 | US$ 88,30 | 11,9% |
| Computação | Container Apps | vCPU workers (sempre ativos: transactions-worker 1×0.5; consolidation-worker 1×0.5) | Consumption | 2.628.000 | vCPU-s | 0,0000336 | US$ 88,30 | 11,9% |
| Computação | Container Apps | vCPU ativa (APIs escalam a zero; ~8h × 22 dias) | Consumption | 2.534.400 | vCPU-s | 0,0000336 | US$ 85,16 | 11,5% |
| Computação | Container Apps | Memória ativa | Consumption | 12.321.600 | GiB-s | 0,0000042 | US$ 51,75 | 7,0% |
| Observabilidade | Log Analytics + Application Insights | Ingestão | PerGB2018 | 10 | GB | 3,45 | US$ 34,50 | 4,7% |
| Computação | Container Apps | Memória workers (sempre ativos) | Consumption | 5.256.000 | GiB-s | 0,0000042 | US$ 22,08 | 3,0% |
| Plataforma | Container Registry | Registro de imagens | Standard | 1 | mês | 20 | US$ 20,00 | 2,7% |
| Dados | PostgreSQL Flexible Server | Computação burstable 1 vCore | B_Standard_B1ms | 1 | instância-mês | 16 | US$ 16,00 | 2,2% |
| Dados | PostgreSQL Flexible Server | Armazenamento | 32 GiB | 32 | GB-mês | 0,17 | US$ 5,44 | 0,7% |
| Borda | Azure Front Door | Requisições + dados | Premium | 1 | mês | 5 | US$ 5,00 | 0,7% |
| Mensageria | Storage Account (Azure Files) | Volume RabbitMQ | LRS 20 GiB | 20 | GB-mês | 0,08 | US$ 1,60 | 0,2% |
| Segurança | Key Vault | Operações | Standard | 20 | 10 mil operações | 0,03 | US$ 0,60 | 0,1% |
| Computação | Container Apps | Franquia gratuita mensal | Consumption | 1 | mês | -7,56 | US$ -7,56 | -1,0% |

| Categoria | Mensal (USD) | % |
|---|---:|---:|
| Borda | US$ 335,00 | 45,2% |
| Computação | US$ 328,02 | 44,3% |
| Observabilidade | US$ 34,50 | 4,7% |
| Dados | US$ 21,44 | 2,9% |
| Plataforma | US$ 20,00 | 2,7% |
| Mensageria | US$ 1,60 | 0,2% |
| Segurança | US$ 0,60 | 0,1% |

## Custo unitário (produção)

Premissa: 15.840.000 lançamentos/mês (20/s em 10h úteis × 22 dias) e leitura do consolidado a 50 rps no pico. Câmbio de referência: R$ 5,40.

- **Custo por mil lançamentos:** US$ 0,14
- **Custo por lançamento:** US$ 0,0001442
- O custo é dominado por capacidade **fixa** (réplicas mínimas para HA, HA do banco e Front Door Premium); o custo marginal por transação é baixo.

## Cenários de crescimento (produção)

| Volume | Mensal (USD) | Custo por mil lançamentos |
|---|---:|---:|
| 1× (15,8 M/mês) | US$ 2.284,08 | US$ 0,14 |
| 2× (31,7 M/mês) | US$ 3.455,40 | US$ 0,11 |
| 5× (79,2 M/mês) | US$ 6.969,33 | US$ 0,09 |
| 10× (158,4 M/mês) | US$ 12.825,90 | US$ 0,08 |

Elasticidade assumida (fração variável por categoria): Borda 35%, Computação 60%, Dados 30%, Mensageria 20%, Segurança 10%, Observabilidade 80%, Plataforma 0%.

## Otimizações mapeadas

| Ambiente | Alvo | Ação | Redução estimada (USD/mês) |
|---|---|---|---:|
| prod | Container Apps | Azure Savings Plan for Compute 1 ano | US$ 159,15 |
| prod | PostgreSQL Flexible Server | Instância reservada 1 ano (somente computação) | US$ 157,19 |
| prod | Log Analytics + Application Insights | Tabelas Basic Logs para logs verbosos + amostragem adaptativa | US$ 87,97 |
| dev | Azure Front Door | Front Door Standard em dev (WAF gerenciado só em prod) | US$ 298,15 |
| dev | Container Apps | Agendar desligamento do RabbitMQ fora do horário comercial | US$ 35,32 |

- **prod:** de US$ 2.284,08 para ~US$ 1.879,76 (-18%).
- **dev:** de US$ 741,16 para ~US$ 407,69 (-45%).

## Governança FinOps aplicada no IaC

- Tags obrigatórias em todos os recursos: `project`, `environment`, `cost-center`, `owner`, `managed-by` (showback/chargeback).
- Orçamento por resource group com alertas automáticos (`modules/platform`).
- Teto diário de ingestão no Log Analytics e amostragem no Application Insights.
- Escala a zero das APIs em dev (os workers mantêm 1 réplica cada); escala por fila (KEDA) no worker do Consolidado em vez de superdimensionar.
- Revisão mensal: comparar custo real × modelo (`cost-model.csv` versionado junto do código).

