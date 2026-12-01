using CashFlow.BuildingBlocks.Domain;

namespace CashFlow.Transactions.Domain.Shared;

// Valor monetário: decimal com no máximo 2 casas e moeda. Pode ser negativo (saldo em cheque especial).
public sealed record Money
{
    public const string DefaultCurrency = "BRL";

    public const int Scale = 2;

    private static readonly string[] SupportedCurrencies = [DefaultCurrency];

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public static Money Zero { get; } = new(0m, DefaultCurrency);

    public decimal Amount { get; }

    public string Currency { get; }

    public bool IsNegative => Amount < 0;

    public bool IsPositive => Amount > 0;

    public static Result<Money> Create(decimal amount) => Create(amount, DefaultCurrency);

    public static Result<Money> Create(decimal amount, string? currency)
    {
        if (currency is null || !SupportedCurrencies.Contains(currency, StringComparer.Ordinal))
        {
            return MoneyErrors.UnsupportedCurrency;
        }

        if (decimal.Round(amount, Scale) != amount)
        {
            return MoneyErrors.InvalidScale;
        }

        return new Money(amount, currency);
    }

    public static Money operator +(Money left, Money right) => left.Add(right);

    public static Money operator -(Money left, Money right) => left.Subtract(right);

    public static Money operator -(Money value) => value.Negate();

    public Money Add(Money other) => new(Amount + SameCurrency(other).Amount, Currency);

    public Money Subtract(Money other) => new(Amount - SameCurrency(other).Amount, Currency);

    public Money Negate() => new(-Amount, Currency);

    private Money SameCurrency(Money other) =>
        string.Equals(Currency, other.Currency, StringComparison.Ordinal)
            ? other
            : throw new InvalidOperationException($"Operação entre moedas diferentes: {Currency} e {other.Currency}.");
}
