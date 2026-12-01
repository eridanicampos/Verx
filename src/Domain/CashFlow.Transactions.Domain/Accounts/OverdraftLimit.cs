using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Domain.Shared;

namespace CashFlow.Transactions.Domain.Accounts;

// Limite de cheque especial: quanto o saldo da conta pode ficar negativo.
public sealed record OverdraftLimit
{
    public const decimal Max = 1_000_000m;

    private OverdraftLimit(Money value)
    {
        Value = value;
    }

    public static OverdraftLimit None { get; } = new(Money.Zero);

    public Money Value { get; }

    public static Result<OverdraftLimit> Create(decimal value)
    {
        if (value is < 0 or > Max)
        {
            return AccountErrors.InvalidOverdraft;
        }

        var money = Money.Create(value);
        return money.IsFailure ? money.Error! : new OverdraftLimit(money.Value);
    }

    // Um saldo é coberto enquanto não fica abaixo do limite negativo.
    public bool Covers(Money balance) => !(balance + Value).IsNegative;
}
