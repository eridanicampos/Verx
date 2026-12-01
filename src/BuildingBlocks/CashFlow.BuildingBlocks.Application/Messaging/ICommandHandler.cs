using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.BuildingBlocks.Application.Messaging;

public interface ICommandHandler<in TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}
