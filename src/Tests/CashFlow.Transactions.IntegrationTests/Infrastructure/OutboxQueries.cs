using CashFlow.Transactions.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace CashFlow.Transactions.IntegrationTests.Infrastructure;

public static class OutboxQueries
{
    public static async Task<int> CountOutboxAsync(this TransactionsDbContext db, Guid accountId, string type)
    {
        var payloads = await db.OutboxMessages.Where(m => m.Type == type).Select(m => m.Payload).ToListAsync();
        return payloads.Count(p => p.Contains(accountId.ToString(), StringComparison.OrdinalIgnoreCase));
    }
}
