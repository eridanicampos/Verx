using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.Application.IntegrationEvents;

internal static class DomainEventOutboxExtensions
{
    // Traduz os eventos de domínio levantados pelo agregado para os contratos publicados (V1) e os
    // enfileira no outbox, na mesma unidade de trabalho que persiste o agregado.
    public static void EnqueueEventsOf(this IOutbox outbox, AggregateRoot aggregate)
    {
        foreach (var domainEvent in aggregate.DomainEvents)
        {
            switch (domainEvent)
            {
                case AccountOpened opened:
                    outbox.Enqueue(new AccountOpenedV1(
                        EventId: Guid.CreateVersion7(opened.OccurredAt),
                        AccountId: opened.AccountId,
                        OccurredAt: opened.OccurredAt));
                    break;

                case TransactionRegistered registered:
                    outbox.Enqueue(new TransactionRegisteredV1(
                        EventId: Guid.CreateVersion7(registered.OccurredAt),
                        TransactionId: registered.TransactionId,
                        AccountId: registered.AccountId,
                        Type: registered.Type.ToCode(),
                        Amount: registered.Amount.Amount,
                        Currency: registered.Amount.Currency,
                        OccurredAt: registered.OccurredAt));
                    break;

                default:
                    throw new InvalidOperationException(
                        $"Evento de domínio sem evento de integração correspondente: {domainEvent.GetType().Name}.");
            }
        }

        aggregate.ClearDomainEvents();
    }
}
