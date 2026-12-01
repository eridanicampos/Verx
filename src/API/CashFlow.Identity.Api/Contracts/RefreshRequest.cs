namespace CashFlow.Identity.Api.Contracts;

public sealed record RefreshRequest(string? RefreshToken, bool UseCookie = false);
