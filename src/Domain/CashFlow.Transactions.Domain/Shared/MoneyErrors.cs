using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Shared;

public static class MoneyErrors
{
    public static readonly Error InvalidScale =
        Error.Validation("money.invalid_scale", "O valor deve ter no máximo 2 casas decimais.");

    public static readonly Error UnsupportedCurrency =
        Error.Validation("money.unsupported_currency", "Moeda não suportada. Apenas BRL é aceito.");
}
