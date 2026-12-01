namespace CashFlow.Transactions.Infrastructure.Messaging;

public interface IMessagePublisher
{
    Task PublishAsync(OutgoingMessage message, CancellationToken cancellationToken);
}
