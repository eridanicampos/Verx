using System.Net;
using System.Net.Http.Json;
using System.Text;
using CashFlow.Consolidation.Infrastructure.Context;
using CashFlow.Consolidation.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.Consolidation.IntegrationTests;

public sealed class MessagingTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private ConsolidationApiFactory _api = null!;
    private ConsolidationWorkerFactory _worker = null!;
    private HttpClient _client = null!;

    public MessagingTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        var database = await _infra.CreateDatabaseAsync();
        _api = new ConsolidationApiFactory(database);
        _client = _api.CreateClientWithToken(TestTokens.Analyst());
        _worker = new ConsolidationWorkerFactory(database, _infra.RabbitMqUri);
        await _worker.WaitForConsumerAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _worker.DisposeAsync();
        await _api.DisposeAsync();
    }

    private async Task<BalanceDto?> BalanceAsync(Guid accountId)
    {
        var response = await _client.GetAsync($"/api/v1/accounts/{accountId}/balance");
        return response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<BalanceDto>() : null;
    }

    [Fact]
    public async Task Published_events_are_consolidated_and_exposed_by_api()
    {
        var accountId = Guid.NewGuid();
        await _worker.PublishAsync("account.opened.v1", Events.AccountOpened(accountId));
        await _worker.PublishAsync("transaction.registered.v1", Events.Transaction(accountId, "credit", 300m));
        await _worker.PublishAsync("transaction.registered.v1", Events.Transaction(accountId, "debit", 120.50m));

        var balance = await BrokerTestExtensions.EventuallyAsync(() => BalanceAsync(accountId), b => b?.Balance == 179.50m);

        balance.ShouldNotBeNull();
        balance.Balance.ShouldBe(179.50m);
        balance.TotalCredits.ShouldBe(300m);
        balance.TotalDebits.ShouldBe(120.50m);
    }

    [Fact]
    public async Task Redelivered_message_is_deduplicated_by_inbox()
    {
        var accountId = Guid.NewGuid();
        var messageId = Guid.NewGuid();
        var evt = Events.Transaction(accountId, "credit", 50m);

        for (var i = 0; i < 3; i++)
        {
            await _worker.PublishAsync("transaction.registered.v1", evt, messageId);
        }

        await _worker.PublishAsync("transaction.registered.v1", Events.Transaction(accountId, "credit", 1m));
        var balance = await BrokerTestExtensions.EventuallyAsync(() => BalanceAsync(accountId), b => b?.Balance == 51m);
        await Task.Delay(500);
        balance = await BalanceAsync(accountId);

        balance!.Balance.ShouldBe(51m);
        await using var scope = _worker.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ConsolidationDbContext>();
        (await db.InboxMessages.CountAsync(m => m.MessageId == messageId)).ShouldBe(1);
        (await db.LedgerEntries.CountAsync(e => e.AccountId == accountId)).ShouldBe(2);
    }

    [Fact]
    public async Task Poison_message_goes_straight_to_dlq_without_retries()
    {
        var messageId = Guid.NewGuid();
        await _worker.PublishRawAsync("transaction.registered.v1", Encoding.UTF8.GetBytes("{ isto não é json"), messageId);

        var dead = await _worker.WaitForDeadLetterAsync(TimeSpan.FromSeconds(10));

        dead.ShouldNotBeNull();
        dead.BasicProperties.MessageId.ShouldBe(messageId.ToString());
        dead.RetryCount().ShouldBe(0);
        dead.BasicProperties.Headers!.ShouldContainKey("x-death");
    }

    [Fact]
    public async Task Business_invalid_message_goes_to_dlq_and_is_not_projected()
    {
        var accountId = Guid.NewGuid();
        await _worker.PublishAsync("transaction.registered.v1", Events.Transaction(accountId, "credit", -10m));

        var dead = await _worker.WaitForDeadLetterAsync(TimeSpan.FromSeconds(10));

        dead.ShouldNotBeNull();
        (await BalanceAsync(accountId)).ShouldBeNull();
    }

    [Fact]
    public async Task Unknown_message_type_goes_to_dlq()
    {
        var conn = await _worker.Broker.GetAsync(CancellationToken.None);
        await using var channel = await conn.CreateChannelAsync();
        await channel.BasicPublishAsync(string.Empty, _worker.Queue, mandatory: true,
            new RabbitMQ.Client.BasicProperties { MessageId = Guid.NewGuid().ToString(), Type = "account.closed.v7" },
            Encoding.UTF8.GetBytes("{}"));

        (await _worker.WaitForDeadLetterAsync(TimeSpan.FromSeconds(10))).ShouldNotBeNull();
    }

    [Fact]
    public async Task Missing_message_id_goes_to_dlq()
    {
        var conn = await _worker.Broker.GetAsync(CancellationToken.None);
        await using var channel = await conn.CreateChannelAsync();
        await channel.BasicPublishAsync(string.Empty, _worker.Queue, mandatory: true,
            new RabbitMQ.Client.BasicProperties { Type = "transaction.registered.v1" },
            Encoding.UTF8.GetBytes("{}"));

        (await _worker.WaitForDeadLetterAsync(TimeSpan.FromSeconds(10))).ShouldNotBeNull();
    }
}
