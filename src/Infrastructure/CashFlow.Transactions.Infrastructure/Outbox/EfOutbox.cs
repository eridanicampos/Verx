using System.Diagnostics;
using System.Text.Json;
using CashFlow.Transactions.Application.IntegrationEvents;
using CashFlow.Transactions.Infrastructure.Context;

namespace CashFlow.Transactions.Infrastructure.Outbox;

internal sealed class EfOutbox : IOutbox
{
    private readonly TransactionsDbContext _db;
    private readonly TimeProvider _clock;

    public EfOutbox(TransactionsDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public void Enqueue<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent
    {
        var payload = JsonSerializer.Serialize(integrationEvent, IntegrationEventJson.Options);
        _db.OutboxMessages.Add(new OutboxMessage(
            integrationEvent.EventId,
            TEvent.EventType,
            payload,
            _clock.GetUtcNow(),
            Activity.Current?.Id));
    }
}
