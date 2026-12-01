using CashFlow.Transactions.Domain.Accounts;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class HolderNameTests
{
    [Fact]
    public void Name_is_trimmed()
    {
        HolderName.Create("  Maria Silva ").Value.Value.ShouldBe("Maria Silva");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_name_is_rejected(string? value)
    {
        HolderName.Create(value).Error.ShouldBe(AccountErrors.HolderNameRequired);
    }

    [Fact]
    public void Name_is_limited_to_200_characters()
    {
        HolderName.Create(new string('a', 200)).IsSuccess.ShouldBeTrue();
        HolderName.Create(new string('a', 201)).Error.ShouldBe(AccountErrors.HolderNameTooLong);
    }

    [Fact]
    public void Equality_is_by_value()
    {
        HolderName.Create("Maria").Value.ShouldBe(HolderName.Create(" Maria ").Value);
        HolderName.Create("Maria").Value.ShouldNotBe(HolderName.Create("João").Value);
    }
}
