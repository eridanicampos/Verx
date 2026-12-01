using System.Globalization;
using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Consolidation.Domain.Ledger;

public static class LedgerErrors
{
    public static readonly Error MissingIdentifiers =
        Error.Validation("ledger.missing_identifiers", "TransactionId/AccountId ausentes.");

    public static Error InvalidAmount(decimal amount) =>
        Error.Validation("ledger.invalid_amount", string.Create(CultureInfo.InvariantCulture, $"Valor inválido: {amount}."));

    public static Error UnsupportedCurrency(string? currency) =>
        Error.Validation("ledger.unsupported_currency", $"Moeda não suportada: {currency}.");

    public static Error UnknownDirection(string? direction) =>
        Error.Validation("ledger.unknown_direction", $"Tipo de lançamento desconhecido: {direction}.");
}
