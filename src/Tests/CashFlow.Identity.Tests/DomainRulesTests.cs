using CashFlow.Identity.Api.Domain;

namespace CashFlow.Identity.Tests;

public sealed class DomainRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Username_is_normalized_the_same_way_on_creation_and_lookup()
    {
        User.NormalizeUsername("  Operador ").ShouldBe("operador");
        User.Create(Guid.NewGuid(), "  Operador ", Roles.Operator, Now).Username.ShouldBe("operador");
    }

    [Theory]
    [InlineData(null, false, false)]
    [InlineData("", false, false)]
    [InlineData("curta", false, true)]
    [InlineData("senha-com-12", true, true)]
    public void Password_policy_separates_strong_enough_from_verifiable(string? password, bool strong, bool verifiable)
    {
        PasswordPolicy.IsStrongEnough(password).ShouldBe(strong);
        PasswordPolicy.IsVerifiable(password).ShouldBe(verifiable);
    }

    [Fact]
    public void Password_longer_than_the_maximum_is_neither_strong_nor_verifiable()
    {
        var tooLong = new string('x', PasswordPolicy.MaxLength + 1);

        PasswordPolicy.IsStrongEnough(tooLong).ShouldBeFalse();
        PasswordPolicy.IsVerifiable(tooLong).ShouldBeFalse();
    }

    [Fact]
    public void Only_a_token_replaced_by_another_counts_as_rotated()
    {
        var active = RefreshToken.Issue(Guid.NewGuid(), Guid.NewGuid(), "h1", Now, TimeSpan.FromDays(1), null);
        var loggedOut = RefreshToken.Issue(Guid.NewGuid(), Guid.NewGuid(), "h2", Now, TimeSpan.FromDays(1), null);
        var rotated = RefreshToken.Issue(Guid.NewGuid(), Guid.NewGuid(), "h3", Now, TimeSpan.FromDays(1), null);

        loggedOut.Revoke(Now, "logout");
        rotated.Revoke(Now, "rotated", replacedBy: Guid.NewGuid());

        active.WasRotated.ShouldBeFalse();
        loggedOut.WasRotated.ShouldBeFalse();
        rotated.WasRotated.ShouldBeTrue();
        rotated.IsActive(Now).ShouldBeFalse();
    }
}
