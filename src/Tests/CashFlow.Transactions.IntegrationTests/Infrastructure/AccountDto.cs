namespace CashFlow.Transactions.IntegrationTests.Infrastructure;

public sealed record AccountDto(Guid Id, string HolderName, string HolderDocumentMasked, decimal Balance, decimal OverdraftLimit, string Status);
