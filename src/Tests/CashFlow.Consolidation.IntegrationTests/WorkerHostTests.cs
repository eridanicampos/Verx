using System.Net;
using CashFlow.Consolidation.Infrastructure.Messaging;
using CashFlow.Consolidation.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CashFlow.Consolidation.IntegrationTests;

// Host do worker: hospeda o consumidor e expõe apenas os endpoints de saúde.
public sealed class WorkerHostTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private string _database = string.Empty;
    private ConsolidationApiFactory _api = null!;

    public WorkerHostTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        _database = await _infra.CreateDatabaseAsync();
        _api = new ConsolidationApiFactory(_database);
        _ = _api.Server;
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    private static async Task<string> ReadyAsync(ConsolidationWorkerFactory worker)
    {
        var response = await worker.CreateClient().GetAsync("/health/ready");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Worker_hosts_the_consumer_and_exposes_only_health_endpoints()
    {
        await using var worker = new ConsolidationWorkerFactory(_database, _infra.RabbitMqUri);
        var http = worker.CreateClient();

        worker.Services.GetServices<IHostedService>().ShouldContain(h => h is TransactionEventsConsumer);
        (await http.GetAsync("/health/live")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await http.GetAsync($"/api/v1/accounts/{Guid.NewGuid()}/balance")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Readiness_is_healthy_while_consuming()
    {
        await using var worker = new ConsolidationWorkerFactory(_database, _infra.RabbitMqUri);
        await worker.WaitForConsumerAsync();

        (await ReadyAsync(worker)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Readiness_is_degraded_when_broker_is_unreachable()
    {
        await using var worker = new ConsolidationWorkerFactory(_database, ConsolidationWorkerFactory.UnreachableBroker);

        (await ReadyAsync(worker)).ShouldBe("Degraded");
        worker.Consumer.IsConsuming.ShouldBeFalse();
    }
}
