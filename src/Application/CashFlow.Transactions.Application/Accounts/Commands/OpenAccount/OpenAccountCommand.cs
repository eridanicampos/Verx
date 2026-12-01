using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.Transactions.Application.Contracts.Accounts;

namespace CashFlow.Transactions.Application.Accounts.Commands.OpenAccount;

// Carrega os valores crus da requisição; as regras ficam nos Value Objects do domínio.
public sealed record OpenAccountCommand(string? HolderName, string? HolderDocument, decimal OverdraftLimit)
    : ICommand<AccountResponse>;
