namespace CashFlow.Identity.Api.Contracts;

public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn, string? RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
