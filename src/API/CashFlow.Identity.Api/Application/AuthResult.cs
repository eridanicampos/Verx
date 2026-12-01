namespace CashFlow.Identity.Api.Application;

public sealed record AuthResult(TokenPair? Tokens, AuthFailure? Failure)
{
    public static AuthResult Ok(TokenPair tokens) => new(tokens, null);

    public static AuthResult Fail(AuthFailure failure) => new(null, failure);
}
