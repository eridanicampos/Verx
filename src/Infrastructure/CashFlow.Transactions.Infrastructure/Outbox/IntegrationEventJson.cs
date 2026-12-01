using System.Text.Json;

namespace CashFlow.Transactions.Infrastructure.Outbox;

public static class IntegrationEventJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
