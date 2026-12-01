# syntax=docker/dockerfile:1.7
# Build multi-stage: SDK só no estágio de build; imagem final apenas com o runtime ASP.NET,
# executando como usuário não-root. Contexto de build = raiz do repositório.
# Worker: sem endpoints de negócio; a porta 8080 serve apenas /health/live e /health/ready.
ARG DOTNET_VERSION=10.0

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION}-alpine AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
# Projetos (csproj + lock) primeiro: o restore fica em camada própria e só é refeito se as dependências mudarem.
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Domain/CashFlow.BuildingBlocks.Domain.csproj src/BuildingBlocks/CashFlow.BuildingBlocks.Domain/packages.lock.json src/BuildingBlocks/CashFlow.BuildingBlocks.Domain/
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Application/CashFlow.BuildingBlocks.Application.csproj src/BuildingBlocks/CashFlow.BuildingBlocks.Application/packages.lock.json src/BuildingBlocks/CashFlow.BuildingBlocks.Application/
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Infrastructure/CashFlow.BuildingBlocks.Infrastructure.csproj src/BuildingBlocks/CashFlow.BuildingBlocks.Infrastructure/packages.lock.json src/BuildingBlocks/CashFlow.BuildingBlocks.Infrastructure/
COPY src/BuildingBlocks/CashFlow.ServiceDefaults/CashFlow.ServiceDefaults.csproj src/BuildingBlocks/CashFlow.ServiceDefaults/packages.lock.json src/BuildingBlocks/CashFlow.ServiceDefaults/
COPY src/Domain/CashFlow.Consolidation.Domain/CashFlow.Consolidation.Domain.csproj src/Domain/CashFlow.Consolidation.Domain/packages.lock.json src/Domain/CashFlow.Consolidation.Domain/
COPY src/Application/CashFlow.Consolidation.Application/CashFlow.Consolidation.Application.csproj src/Application/CashFlow.Consolidation.Application/packages.lock.json src/Application/CashFlow.Consolidation.Application/
COPY src/Infrastructure/CashFlow.Consolidation.Infrastructure/CashFlow.Consolidation.Infrastructure.csproj src/Infrastructure/CashFlow.Consolidation.Infrastructure/packages.lock.json src/Infrastructure/CashFlow.Consolidation.Infrastructure/
COPY src/Workers/CashFlow.Consolidation.Worker/CashFlow.Consolidation.Worker.csproj src/Workers/CashFlow.Consolidation.Worker/packages.lock.json src/Workers/CashFlow.Consolidation.Worker/
# Restore em modo travado: falha se o lock divergir.
RUN dotnet restore src/Workers/CashFlow.Consolidation.Worker/CashFlow.Consolidation.Worker.csproj --locked-mode
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Domain/ src/BuildingBlocks/CashFlow.BuildingBlocks.Domain/
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Application/ src/BuildingBlocks/CashFlow.BuildingBlocks.Application/
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Infrastructure/ src/BuildingBlocks/CashFlow.BuildingBlocks.Infrastructure/
COPY src/BuildingBlocks/CashFlow.ServiceDefaults/ src/BuildingBlocks/CashFlow.ServiceDefaults/
COPY src/Domain/CashFlow.Consolidation.Domain/ src/Domain/CashFlow.Consolidation.Domain/
COPY src/Application/CashFlow.Consolidation.Application/ src/Application/CashFlow.Consolidation.Application/
COPY src/Infrastructure/CashFlow.Consolidation.Infrastructure/ src/Infrastructure/CashFlow.Consolidation.Infrastructure/
COPY src/Workers/CashFlow.Consolidation.Worker/ src/Workers/CashFlow.Consolidation.Worker/
RUN dotnet publish src/Workers/CashFlow.Consolidation.Worker/CashFlow.Consolidation.Worker.csproj -c Release -o /app --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}-alpine AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=1 \
    SecretsPath=/run/secrets
COPY --from=build --chown=root:root --chmod=0555 /app ./
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=5 \
  CMD wget -qO- http://127.0.0.1:8080/health/live >/dev/null || exit 1
ENTRYPOINT ["dotnet", "CashFlow.Consolidation.Worker.dll"]
