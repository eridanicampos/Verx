---
status: accepted
date: 2026-11-25
---

# ADR-0021 — Workers de mensageria em processos separados das APIs

- **Status:** Aceito
- **Data:** 2026-11-25
- **Complementa:** [ADR-0012](0012-transactional-outbox-e-inbox.md) (o padrão Outbox/Inbox não muda; muda onde ele roda)

## Contexto
O `OutboxProcessor` (publica no RabbitMQ os eventos gravados no outbox) e o `TransactionEventsConsumer` (consome os eventos e projeta o consolidado) rodavam como `BackgroundService` dentro do processo das APIs de Lançamentos e de Consolidado. A avaliação técnica apontou o problema. Os efeitos práticos eram:

- **Escala acoplada.** A API escala por tráfego HTTP e o consumidor por profundidade de fila. No mesmo processo, escalar um arrasta o outro: mais réplicas para atender leituras significavam mais consumidores e mais conexões ao banco sem necessidade, e um acúmulo na fila só podia ser resolvido subindo réplicas de API.
- **Falha compartilhada.** Um laço de retry agressivo, um pico de memória na projeção ou uma mensagem que derrubasse o processo afetavam as requisições HTTP da mesma réplica. O contrário também valia: um deploy ou reinício da API interrompia a publicação e o consumo.
- **Saúde misturada.** O `/health/ready` da API incluía RabbitMQ, backlog do outbox e consumidor. Para o broker fora do ar não tirar a API de rotação, essas verificações eram rebaixadas a *Degraded*, o que deixava o sinal ambíguo.
- **Privilégio maior que o necessário.** As duas APIs recebiam a credencial do broker, embora nenhuma requisição HTTP publique ou consuma mensagens.

## Decisão
Dois hosts novos em `src/Workers`, um por serviço:

| Worker | Hospeda | Porta local | Health `ready` |
|---|---|---|---|
| `CashFlow.Transactions.Worker` | `OutboxProcessor` | 5011 | PostgreSQL, RabbitMQ, backlog do outbox |
| `CashFlow.Consolidation.Worker` | `TransactionEventsConsumer` | 5012 | PostgreSQL, consumidor |

- São hosts web mínimos: o único tráfego HTTP são as probes `/health/live` e `/health/ready`. Não expõem API, não validam JWT e não têm ingress.
- **As APIs deixaram de conhecer o broker.** Não registram hosted services, não recebem credencial do RabbitMQ, e o `ready` delas verifica só o PostgreSQL. A API de Lançamentos grava o evento na tabela de outbox e termina aí.
- A camada Infrastructure de cada serviço expõe registros separados: persistência para os dois hosts, `AddOutboxPublishing` e `AddEventConsumer` só para os workers.
- **Migrations continuam com a API.** O worker sobe depois da API do mesmo serviço (`depends_on` no compose, `WaitFor` no Aspire).
- **Escala:**
  - worker do outbox: réplicas fixas (1 em dev, 2 em prod). Ele faz polling no banco; não há evento externo que o acorde do zero. Várias réplicas não duplicam trabalho por causa do `FOR UPDATE SKIP LOCKED`.
  - worker do consolidado: KEDA pela profundidade da fila `consolidation.transactions`, **com mínimo de 1 réplica inclusive em dev**. É o consumidor que declara a fila na subida; com zero réplicas em um ambiente novo a fila não existiria e a regra de escala nunca dispararia.
- Cada worker tem Dockerfile, serviço no compose (`transactions-worker`, `consolidation-worker`), Container App sem ingress e identidade gerenciada próprios.

## Processo separado × `BackgroundService` no host da API

| Critério | Workers separados | `BackgroundService` na API |
|---|---|---|
| Escala | Independente: HTTP por tráfego, consumidor por fila | Única: uma dimensão arrasta a outra |
| Isolamento de falha | Queda ou saturação do worker não afeta requisições, e vice-versa | Mesmo processo, mesma memória, mesmo pool de conexões |
| Deploy | API e worker reiniciam separadamente | Todo deploy da API interrompe a mensageria |
| Sinal de saúde | Cada host responde pelo que faz | Verificações rebaixadas para não derrubar a API |
| Credenciais | API sem acesso ao broker | API com credencial do broker |
| Unidades implantáveis | 5 serviços .NET além do Gateway | 3 |
| Custo fixo | Maior: réplicas mínimas dos workers sempre ligadas | Menor: aproveita as réplicas da API |
| Simplicidade local | Mais processos para subir e depurar | Um processo por serviço |

## Alternativas consideradas
- **Manter `BackgroundService` na API:** menos peças e menor custo fixo. É uma escolha defensável para um sistema pequeno, e foi a original; rejeitada pelos quatro efeitos descritos no contexto, que crescem justamente no pico, quando a separação mais importa.
- **Mesma imagem, modo por configuração** (a API sobe como worker com uma flag): economiza uma imagem, mas o binário do worker carregaria todo o pipeline HTTP e a API carregaria o código de mensageria; a separação de credenciais e de health passaria a depender de configuração correta em vez de composição.
- **Jobs acionados por evento (Container Apps Jobs / Functions):** servem ao consumidor, mas não ao outbox, que precisa de um processo vivo fazendo polling. O tempo de partida a frio também entraria na defasagem do consolidado.
- **CDC (Debezium) no lugar do worker do outbox:** elimina o polling, mas traz Kafka Connect ou equivalente; continua no roadmap como evolução, não como pré-requisito.
- **Worker Service sem HTTP (`Microsoft.NET.Sdk.Worker`):** mais enxuto, mas sem endpoint as probes do orquestrador teriam de ser por comando ou TCP. Um host web que só responde health mantém o mesmo modelo de probe das APIs.

## Consequências
- ➕ O pico de leitura no consolidado e o pico de eventos na fila são atendidos por escalas diferentes.
- ➕ Falha ou reinício de um lado não interrompe o outro; a API de Lançamentos continua aceitando lançamentos com o worker parado (o outbox acumula).
- ➕ As APIs perderam a dependência e a credencial do broker; o `ready` de cada host diz a verdade sobre o que aquele host faz.
- ➖ **Custo operacional maior:** duas imagens, dois deploys, dois conjuntos de logs e alertas a mais. Em produção são 4 réplicas adicionais de 0,5 vCPU/1 GiB (cerca de US$ 220/mês a preço de lista); em dev, 2 réplicas sempre ligadas (cerca de US$ 110/mês), que antes não existiam porque as APIs escalam a zero. Detalhes em [estimativa de custos](../finops/estimativa-custos.md).
- ➖ **Dev deixou de escalar totalmente a zero**, por causa do mínimo de 1 réplica do consumidor e do worker do outbox.
- ➖ **Ordem de subida passou a importar:** o worker depende de a API já ter aplicado as migrations. Em um deploy que altera o esquema, o worker novo pode subir antes da API nova; as migrations precisam ser compatíveis com a versão anterior (expandir antes de contrair), ou o esquema deve ser aplicado por um job de migração antes dos dois.
- ➖ **Um worker parado não aparece nas requisições.** Com o outbox parado, a API segue respondendo 201 e o consolidado apenas atrasa. A detecção depende dos alertas de backlog do outbox e de profundidade de fila ([runbooks](../operacao/runbooks.md)), não mais de um health agregado na API.
- ➖ Mais processos no desenvolvimento local: seis serviços .NET em vez de quatro. O AppHost do Aspire ([ADR-0022](0022-aspire-apphost-para-desenvolvimento-local.md)) e o perfil de inicialização múltipla do Visual Studio reduzem esse atrito.
- ➖ O código de domínio e de infraestrutura é o mesmo nos dois hosts de cada serviço; API e worker do mesmo serviço devem ser implantados na mesma versão.
