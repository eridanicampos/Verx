---
status: accepted
date: 2026-11-25
---

# ADR-0022 — .NET Aspire AppHost para o desenvolvimento local

- **Status:** Aceito
- **Data:** 2026-11-25

## Contexto
Havia dois jeitos de rodar o sistema localmente, e nenhum era bom para programar:

- **`docker compose up`** sobe tudo em imagens endurecidas. É fiel ao que é implantado, mas cada alteração de código pede um rebuild de imagem, e não há depurador.
- **Depuração na IDE** exigia subir PostgreSQL e RabbitMQ pelo compose, derivar segredos de desenvolvimento com um script (`derive-dev-secrets.ps1`), garantir que os containers das APIs estivessem parados (para não disputar a fila e o outbox) e iniciar os projetos na ordem certa. Para ver traces era preciso ainda subir o Jaeger.

Com os workers em processos próprios ([ADR-0021](0021-workers-em-processos-separados.md)) o segundo caminho passou a ter seis processos .NET. A avaliação técnica apontou que o .NET Aspire simplificaria essa orquestração.

## Decisão
Adicionar o projeto `src/Aspire/CashFlow.AppHost` (Aspire 17, .NET 10) como **orquestrador do ambiente de desenvolvimento**. Um comando (`dotnet run --project src/Aspire/CashFlow.AppHost`) sobe:

- PostgreSQL (um servidor, três bancos) e RabbitMQ com management, em containers;
- as três APIs, os dois workers e o Gateway como **processos .NET locais**, compilados do código-fonte e depuráveis;
- o front estático em nginx;
- o dashboard do Aspire, com recursos, logs, traces e métricas de todos os serviços.

O AppHost declara a ordem de subida (`WaitFor`: banco → API → worker; broker → worker), injeta por variável de ambiente as mesmas chaves de configuração que o compose entrega por arquivo, e gera os segredos de desenvolvimento na primeira execução, guardando-os fora do repositório.

Limites da decisão:

- **O `docker-compose.yml` continua sendo o caminho do CI, do teste de carga e da demonstração.** É ele que valida o que vai para produção: imagens, usuário não-root, sistema de arquivos somente leitura, limites de recurso, healthchecks de container, usuários de banco de menor privilégio.
- **O Aspire não é usado para implantar.** A infraestrutura de nuvem continua definida em Terraform ([ADR-0009](0009-azure-container-apps.md)); o AppHost não gera manifestos nem substitui o IaC.
- **Os serviços não dependem do Aspire para rodar.** Não usam os pacotes de integração de cliente do Aspire: o AppHost só define variáveis de ambiente que o chassi ([ADR-0017](0017-chassi-tecnico-compartilhado.md)) já lia. O `CashFlow.ServiceDefaults` tem o nome da convenção do Aspire, mas é o chassi de hospedagem do projeto, usado igualmente no compose e na nuvem.

Guia de uso em [`src/Aspire/README.md`](../../src/Aspire/README.md).

## Aspire × só docker-compose

| Critério | Aspire AppHost | docker-compose |
|---|---|---|
| Ciclo editar → executar | Processo local, sem build de imagem; depurador da IDE | Rebuild da imagem a cada mudança; sem depurador |
| Ordem de subida e configuração | Em C#, tipada, no mesmo repositório dos serviços | YAML com `depends_on` e healthchecks |
| Observabilidade local | Dashboard já ligado (logs, traces, métricas) | Jaeger opcional, só traces |
| Fidelidade com produção | Baixa: processos locais, superusuário único no banco, sem endurecimento | Alta: as mesmas imagens e restrições |
| Segredos | Gerados pelo Aspire, em variável de ambiente | Arquivos em `secrets/`, como Docker secrets |
| Dados | Descartados a cada execução | Persistem em volumes |
| Requisitos | SDK do .NET 10, Docker e o bundle do Aspire CLI | Só Docker |
| Uso no CI | Não | Sim |

## Alternativas consideradas
- **Só docker-compose** (com `docker compose watch` ou volumes para recarregar código): mantém uma ferramenta única, mas depurar dentro do container é mais lento e mais frágil do que na IDE, e o endurecimento das imagens (somente leitura, não-root) teria de ser afrouxado em um perfil de desenvolvimento, criando uma segunda variante do compose.
- **Manter o fluxo manual** (compose para a infraestrutura + script de segredos + inicialização múltipla na IDE): funciona e continua disponível, mas é o atrito que motivou a decisão.
- **Tilt ou Skaffold com Kubernetes local:** aproximam o ambiente local de um cluster, mas a plataforma alvo é Container Apps, não Kubernetes gerenciado por nós; seria fidelidade a algo que não usamos.
- **Aspire também para implantar** (`azd` a partir do AppHost): unificaria local e nuvem, mas duplicaria ou substituiria o Terraform, que já cobre rede privada, Key Vault, WAF e orçamento. Fora de questão enquanto o IaC for Terraform.

## Consequências
- ➕ Um comando sobe o ambiente inteiro, na ordem certa, com depuração e telemetria.
- ➕ A topologia (quem depende de quem, quais variáveis cada serviço recebe) fica expressa em código revisável.
- ➕ Nenhum segredo de desenvolvimento versionado nem derivado por script nesse fluxo.
- ➖ **Dois caminhos de execução local para manter em sincronia.** Uma variável nova de um serviço precisa entrar no AppHost **e** no compose (e no Terraform). Nada automatiza essa conferência; um serviço pode funcionar no Aspire e falhar no compose por configuração esquecida. O CI só exercita o compose.
- ➖ **Passar no Aspire não prova que funciona em produção.** O ambiente do Aspire é menos restrito (superusuário de banco, sem sistema de arquivos somente leitura, sem limites de recurso). A validação de empacotamento e de privilégios continua sendo o compose.
- ➖ **Mais uma ferramenta e mais uma dependência de versão.** O Aspire 17 exige o bundle do Aspire CLI (dashboard e DCP); se não estiver instalado, o build baixa o pacote. O AppHost também exige `Microsoft.Extensions.*` em versão acima da fixada para os serviços, tratada como exceção no próprio projeto. O Aspire evolui rápido: trocar de versão principal tende a exigir ajustes no AppHost.
- ➖ **O AppHost não é coberto por teste automatizado nem pelo CI**: ele compila com a solução, mas ninguém o executa no pipeline. Pode quebrar em tempo de execução sem que um PR acuse.
- ➖ Os dados são descartados a cada execução; cenários que dependem de histórico precisam do compose ou de recriar a massa.
- ➖ A chave de assinatura dos tokens é efêmera nesse modo: reiniciar o Identity invalida os tokens emitidos.
