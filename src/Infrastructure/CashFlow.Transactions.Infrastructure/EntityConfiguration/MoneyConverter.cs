using CashFlow.Transactions.Domain.Shared;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CashFlow.Transactions.Infrastructure.EntityConfiguration;

// Money é persistido apenas como o valor decimal: a moeda é única (BRL) e não tem coluna.
internal sealed class MoneyConverter : ValueConverter<Money, decimal>
{
    public MoneyConverter()
        : base(money => money.Amount, value => Money.Create(value).Value)
    {
    }
}
