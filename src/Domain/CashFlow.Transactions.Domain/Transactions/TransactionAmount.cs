using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Domain.Shared;

namespace CashFlow.Transactions.Domain.Transactions;

// Valor de um lançamento: sempre positivo (o sinal vem do tipo), limitado e com no máximo 2 casas.
public sealed record TransactionAmount
{
    public const decimal Max = 10_000_000m;

    private TransactionAmount(Money value)
    {
        Value = value;
    }

    public Money Value { get; }

    public static Result<TransactionAmount> Create(decimal value)
    {
        if (value <= 0)
        {
            return TransactionErrors.InvalidAmount;
        }

        if (value > Max)
        {
            return TransactionErrors.AmountExceedsLimit;
        }

        var money = Money.Create(value);
        return money.IsFailure ? money.Error! : new TransactionAmount(money.Value);
    }
}
