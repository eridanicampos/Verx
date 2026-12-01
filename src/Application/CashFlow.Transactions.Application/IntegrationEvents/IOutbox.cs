namespace CashFlow.Transactions.Application.IntegrationEvents;

public interface IOutbox
{
    void Enqueue<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent;
}
