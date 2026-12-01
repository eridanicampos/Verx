---
status: accepted
date: 2026-11-25
---

# ADR-0016 — Teste de carga com k6 (substitui o CashFlow.LoadTest)

- **Status:** Aceito
- **Data:** 2026-11-25
- **Substitui:** [ADR-0015](0015-teste-de-carga-proprio.md)

## Contexto
O requisito de volumetria continua o mesmo: em dias de pico o serviço de consolidado recebe **50 requisições/s com no máximo 5% de perda**, e isso precisa ser comprovado de forma automatizada e repetível no CI.

O ADR-0015 resolveu isso com um gerador de carga próprio (`src/Tests/CashFlow.LoadTest`), para não depender de NBomber (licença comercial para organizações) nem de k6 (AGPL-3.0). A avaliação técnica do projeto apontou o problema dessa escolha: um gerador de carga escrito em casa é código a manter e a validar (agendamento, percentis, modelo de carga), e o resultado que ele produz tem menos credibilidade do que o de uma ferramenta consolidada de mercado, que qualquer pessoa do time já conhece e sabe ler.

A objeção de licença ao k6, revista, não se sustenta para este uso (ver "Licença").

## Decisão
Usar **k6** para os testes de carga, com scripts em [`tests/load/`](../../tests/load/README.md), executado pela imagem oficial `grafana/k6` (versão fixada), e remover o projeto `CashFlow.LoadTest`.

O que o teste próprio garantia foi preservado:

- **Modelo aberto**: executor `constant-arrival-rate`, que mantém a taxa de chegada independentemente da latência e evita *coordinated omission*. Iterações que o gerador não consegue disparar são contadas como perda.
- **Cenários** `consolidated` (leituras), `transactions` (escritas) e `mixed` (ambos).
- **Critérios de aprovação** parametrizáveis como `thresholds` do k6 (taxa de erro, p95, iterações não disparadas): threshold reprovado encerra o k6 com código 99 e reprova o pipeline.
- **Verificação de consistência** no `teardown()`: saldo consolidado = saldo transacional = soma do extrato em cada conta, sem lançamento repetido, e total confirmado ao cliente igual ao total gravado.
- **Relatório** Markdown e JSON gerado por `handleSummary`, publicado como artefato do CI (`loadtest-results/`).

No CI (`containers-e2e`) o k6 roda com `docker run` pelo script `tests/load/run.sh`, o mesmo usado na máquina do desenvolvedor, em vez das actions `grafana/setup-k6-action`/`grafana/run-k6-action`: um único caminho de execução, versão fixada em um lugar só e nenhuma action de terceiros a mais no pipeline.

## Licença
O k6 é AGPL-3.0, licença fora da allowlist do [ADR-0007](0007-bibliotecas-e-licencas.md). A allowlist trata de **bibliotecas ligadas ao código e distribuídas com ele**. O k6 é usado como **ferramenta externa de execução**: um binário de terceiros, não modificado, que roda em container separado e conversa com o sistema apenas por HTTP. Nada dele é ligado, incorporado nem distribuído com o CashFlow, e os scripts em `tests/load/` são código do projeto que o k6 apenas interpreta. As obrigações de copyleft da AGPL recaem sobre quem modifica o k6 ou o oferece como serviço em rede, o que não é o caso. É a mesma situação de PostgreSQL, RabbitMQ e Terraform, já listados como ferramentas em [`docs/governanca/licencas.md`](../governanca/licencas.md).

Limite da decisão: importar o k6 como biblioteca Go, distribuir um k6 modificado ou construir extensões (xk6) muda essa análise e exige novo parecer.

## Alternativas consideradas
- **Manter o `CashFlow.LoadTest`**: sem dependência externa, mas mantém o custo e a baixa credibilidade apontados na avaliação. Rejeitada.
- **NBomber**: permitiria escrever os cenários em C#, mas exige licença comercial para uso em organizações. Rejeitada pelo ADR-0007.
- **JMeter / Azure Load Testing**: Apache-2.0 e com serviço gerenciado no Azure, porém com cenários em XML, pouco amigáveis a revisão de código, e mais pesado para rodar a cada pipeline. Continua sendo a evolução natural para testes de escala distribuídos em vários agentes, fora do CI.

## Consequências
- ➕ Ferramenta padrão de mercado, com modelo de carga, percentis e thresholds já validados; menos código próprio.
- ➕ Cenários versionados em JavaScript, revisáveis em PR; rampas, estágios e outros executores disponíveis sem implementação.
- ➕ O job de containers do CI não precisa mais do SDK do .NET.
- ➖ Os cenários saem do C#: não compartilham tipos com a solução e exigem Docker para rodar.
- ➖ O k6 não tem estado compartilhado entre VUs: a renovação do token é feita por VU e a conferência "confirmado ao cliente × gravado" é calculada no relatório, não em um threshold; por isso o `run.sh` também verifica o veredito do relatório.
- ➖ Uma ferramenta AGPL passa a fazer parte do pipeline; o uso permitido está delimitado acima.

## Resultados de referência
Ver [`docs/testes/estrategia-de-testes.md`](../testes/estrategia-de-testes.md#resultados-de-carga).
