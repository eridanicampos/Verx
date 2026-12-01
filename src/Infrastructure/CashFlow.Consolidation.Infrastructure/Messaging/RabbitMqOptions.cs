using CashFlow.BuildingBlocks.Infrastructure.Messaging;

namespace CashFlow.Consolidation.Infrastructure.Messaging;

public sealed class RabbitMqOptions : RabbitMqConnectionOptions
{
    public RabbitMqOptions()
    {
        ClientProvidedName = "cashflow-consolidation";
    }

    public string SourceExchange { get; set; } = "cashflow.transactions";

    public string Queue { get; set; } = "consolidation.transactions";

    public ushort PrefetchCount { get; set; } = 32;

    public int MaxRetries { get; set; } = 5;

    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(5);

    public string RetryQueue => $"{Queue}.retry";

    public string DeadLetterExchange => $"{Queue}.dlx";

    public string DeadLetterQueue => $"{Queue}.dlq";
}
