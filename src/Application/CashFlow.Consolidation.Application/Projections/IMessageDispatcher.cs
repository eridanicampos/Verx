using CashFlow.Consolidation.Application.Messages;

namespace CashFlow.Consolidation.Application.Projections;

public interface IMessageDispatcher
{
    Task<MessageOutcome> DispatchAsync(Guid messageId, string? messageType, ReadOnlyMemory<byte> body, CancellationToken cancellationToken);
}
