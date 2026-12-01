using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Application.Contracts.Transactions;
using CashFlow.Transactions.Application.Transactions.Services;
using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.Application.Transactions.Commands.RegisterTransaction;

public sealed class RegisterTransactionCommandHandler : ICommandHandler<RegisterTransactionCommand, RegisterTransactionResponse>
{
    private readonly ITransactionService _service;

    public RegisterTransactionCommandHandler(ITransactionService service)
    {
        _service = service;
    }

    public async Task<Result<RegisterTransactionResponse>> HandleAsync(
        RegisterTransactionCommand command,
        CancellationToken cancellationToken)
    {
        var type = TransactionTypes.Parse(command.Type);
        var amount = TransactionAmount.Create(command.Amount);
        var description = TransactionDescription.Create(command.Description);
        var idempotencyKey = IdempotencyKey.Create(command.IdempotencyKey);
        if (Result.FirstError(type, amount, description, idempotencyKey) is { } error)
        {
            return error;
        }

        var result = await _service.RegisterAsync(
            command.AccountId,
            type.Value,
            amount.Value,
            description.Value,
            idempotencyKey.Value,
            cancellationToken);

        return result.IsFailure
            ? result.Error!
            : new RegisterTransactionResponse(TransactionResponse.From(result.Value.Transaction), result.Value.Replayed);
    }
}
