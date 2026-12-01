namespace CashFlow.Identity.Api.Infrastructure;

public sealed class SeedUserOptions
{
    public string Username { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}
