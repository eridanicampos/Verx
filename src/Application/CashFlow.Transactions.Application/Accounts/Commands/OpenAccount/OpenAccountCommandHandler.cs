using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Application.Accounts.Services;
using CashFlow.Transactions.Application.Contracts.Accounts;
using CashFlow.Transactions.Domain.Accounts;

namespace CashFlow.Transactions.Application.Accounts.Commands.OpenAccount;

public sealed class OpenAccountCommandHandler : ICommandHandler<OpenAccountCommand, AccountResponse>
{
    private readonly IAccountService _service;

    public OpenAccountCommandHandler(IAccountService service)
    {
        _service = service;
    }

    public async Task<Result<AccountResponse>> HandleAsync(OpenAccountCommand command, CancellationToken cancellationToken)
    {
        var holderName = HolderName.Create(command.HolderName);
        var document = Document.Create(command.HolderDocument);
        var overdraftLimit = OverdraftLimit.Create(command.OverdraftLimit);
        if (Result.FirstError(holderName, document, overdraftLimit) is { } error)
        {
            return error;
        }

        var result = await _service.OpenAsync(holderName.Value, document.Value, overdraftLimit.Value, cancellationToken);

        return result.IsFailure ? result.Error! : AccountResponse.From(result.Value);
    }
}
