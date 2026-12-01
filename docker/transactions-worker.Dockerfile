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
COPY src/Domain/CashFlow.Transactions.Domain/CashFlow.Transactions.Domain.csproj src/Domain/CashFlow.Transactions.Domain/packages.lock.json src/Domain/CashFlow.Transactions.Domain/
COPY src/Application/CashFlow.Transactions.Application/CashFlow.Transactions.Application.csproj src/Application/CashFlow.Transactions.Application/packages.lock.json src/Application/CashFlow.Transactions.Application/
COPY src/Infrastructure/CashFlow.Transactions.Infrastructure/CashFlow.Transactions.Infrastructure.csproj src/Infrastructure/CashFlow.Transactions.Infrastructure/packages.lock.json src/Infrastructure/CashFlow.Transactions.Infrastructure/
COPY src/Workers/CashFlow.Transactions.Worker/CashFlow.Transactions.Worker.csproj src/Workers/CashFlow.Transactions.Worker/packages.lock.json src/Workers/CashFlow.Transactions.Worker/
# Restore em modo travado: falha se o lock divergir.
RUN dotnet restore src/Workers/CashFlow.Transactions.Worker/CashFlow.Transactions.Worker.csproj --locked-mode
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Domain/ src/BuildingBlocks/CashFlow.BuildingBlocks.Domain/
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Application/ src/BuildingBlocks/CashFlow.BuildingBlocks.Application/
COPY src/BuildingBlocks/CashFlow.BuildingBlocks.Infrastructure/ src/BuildingBlocks/CashFlow.BuildingBlocks.Infrastructure/
COPY src/BuildingBlocks/CashFlow.ServiceDefaults/ src/BuildingBlocks/CashFlow.ServiceDefaults/
COPY src/Domain/CashFlow.Transactions.Domain/ src/Domain/CashFlow.Transactions.Domain/
COPY src/Application/CashFlow.Transactions.Application/ src/Application/CashFlow.Transactions.Application/
COPY src/Infrastructure/CashFlow.Transactions.Infrastructure/ src/Infrastructure/CashFlow.Transactions.Infrastructure/
COPY src/Workers/CashFlow.Transactions.Worker/ src/Workers/CashFlow.Transactions.Worker/
RUN dotnet publish src/Workers/CashFlow.Transactions.Worker/CashFlow.Transactions.Worker.csproj -c Release -o /app --no-restore -p:UseAppHost=false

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
ENTRYPOINT ["dotnet", "CashFlow.Transactions.Worker.dll"]
