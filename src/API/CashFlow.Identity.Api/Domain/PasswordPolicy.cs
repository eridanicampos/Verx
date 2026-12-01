using System.Diagnostics.CodeAnalysis;

namespace CashFlow.Identity.Api.Domain;

public static class PasswordPolicy
{
    public const int MinLength = 12;

    // Limita o custo do hash: senhas maiores são recusadas antes de qualquer verificação.
    public const int MaxLength = 256;

    public static bool IsStrongEnough([NotNullWhen(true)] string? password) =>
        password is not null && password.Length >= MinLength && password.Length <= MaxLength;

    public static bool IsVerifiable([NotNullWhen(true)] string? password) =>
        !string.IsNullOrEmpty(password) && password.Length <= MaxLength;
}
