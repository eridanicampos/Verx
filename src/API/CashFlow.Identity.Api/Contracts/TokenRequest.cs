namespace CashFlow.Identity.Api.Contracts;

public sealed record TokenRequest(string? Username, string? Password, bool UseCookie = false);
