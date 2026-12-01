using System.Net;
using CashFlow.BuildingBlocks.Infrastructure.Messaging;
using CashFlow.Consolidation.Infrastructure.Messaging;
using CashFlow.Consolidation.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CashFlow.Consolidation.IntegrationTests;

// A API não hospeda mensageria: sobe, fica pronta e responde consultas sem nenhum broker configurado.
public sealed class ApiHostTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private ConsolidationApiFactory _api = null!;

    public ApiHostTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        _api = new ConsolidationApiFactory(await _infra.CreateDatabaseAsync());
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public void Api_host_registers_no_broker_and_no_consumer()
    {
        var services = _api.Services;

        services.GetServices<IHostedService>().ShouldNotContain(h => h is TransactionEventsConsumer);
        services.GetService<TransactionEventsConsumer>().ShouldBeNull();
        services.GetService<RabbitMqConnection>().ShouldBeNull();
    }

    [Fact]
    public async Task Api_is_ready_and_answers_queries_without_broker()
    {
        var ready = await _api.CreateClient().GetAsync("/health/ready");
        ready.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ready.Content.ReadAsStringAsync()).ShouldBe("Healthy");

        var client = _api.CreateClientWithToken(TestTokens.Analyst());
        (await client.GetAsync($"/api/v1/accounts/{Guid.NewGuid()}/balance")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
