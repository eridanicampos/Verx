using CashFlow.BuildingBlocks.Infrastructure.Messaging;

namespace CashFlow.Transactions.Infrastructure.Messaging;

public sealed class RabbitMqOptions : RabbitMqConnectionOptions
{
    public RabbitMqOptions()
    {
        ClientProvidedName = "cashflow-transactions";
    }

    public string Exchange { get; set; } = "cashflow.transactions";

    public TimeSpan PublishTimeout { get; set; } = TimeSpan.FromSeconds(10);
}
