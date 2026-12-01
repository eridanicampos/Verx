namespace CashFlow.Transactions.Api.Configuration;

// O nome da política é o próprio escopo exigido no token.
internal static class AuthorizationPolicies
{
    public const string Write = "transactions:write";
    public const string Read = "transactions:read";
}
