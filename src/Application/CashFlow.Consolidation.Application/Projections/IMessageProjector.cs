using CashFlow.Consolidation.Application.Messages;

namespace CashFlow.Consolidation.Application.Projections;

public interface IMessageProjector<in TMessage>
{
    Task<MessageOutcome> ProjectAsync(Guid messageId, TMessage message, CancellationToken cancellationToken);
}
