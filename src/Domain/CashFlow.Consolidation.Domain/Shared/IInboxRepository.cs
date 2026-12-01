namespace CashFlow.Consolidation.Domain.Shared;

public interface IInboxRepository
{
    Task<bool> TryRegisterAsync(Guid messageId, string messageType, CancellationToken cancellationToken);
}
