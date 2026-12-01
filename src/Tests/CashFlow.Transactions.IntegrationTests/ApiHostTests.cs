using System.Net;
using CashFlow.BuildingBlocks.Infrastructure.Messaging;
using CashFlow.Transactions.Infrastructure.Context;
using CashFlow.Transactions.Infrastructure.Messaging;
using CashFlow.Transactions.Infrastructure.Outbox;
using CashFlow.Transactions.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CashFlow.Transactions.IntegrationTests;

// A API não hospeda mensageria: sobe, fica pronta e aceita lançamentos sem nenhum broker configurado.
public sealed class ApiHostTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private TransactionsApiFactory _api = null!;

    public ApiHostTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        _api = new TransactionsApiFactory(await _infra.CreateDatabaseAsync());
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public void Api_host_registers_no_broker_and_no_outbox_relay()
    {
        var services = _api.Services;

        services.GetServices<IHostedService>().ShouldNotContain(h => h is OutboxProcessor);
        services.GetService<OutboxProcessor>().ShouldBeNull();
        services.GetService<IMessagePublisher>().ShouldBeNull();
        services.GetService<RabbitMqConnection>().ShouldBeNull();
    }

    [Fact]
    public async Task Api_is_ready_and_registers_transactions_without_broker()
    {
        var ready = await _api.CreateClient().GetAsync("/health/ready");
        ready.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ready.Content.ReadAsStringAsync()).ShouldBe("Healthy");

        var client = _api.CreateClientWithToken(TestTokens.Operator());
        var account = await client.OpenAccountAsync();
        (await client.PostTransactionAsync(account.Id, "credit", 25m, "k-sem-broker")).StatusCode.ShouldBe(HttpStatusCode.Created);

        // Os eventos ficam pendentes na tabela até o worker publicar.
        await using var scope = _api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TransactionsDbContext>();
        (await db.OutboxMessages.CountAsync(m => m.ProcessedAt == null)).ShouldBe(2);
    }
}
