namespace CashFlow.Consolidation.Api.Configuration;

// O nome da política é o próprio escopo exigido no token.
internal static class AuthorizationPolicies
{
    public const string Read = "balances:read";
}
