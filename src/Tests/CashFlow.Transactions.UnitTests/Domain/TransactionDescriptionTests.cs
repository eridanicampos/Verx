using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class TransactionDescriptionTests
{
    [Fact]
    public void Description_is_trimmed()
    {
        TransactionDescription.Create("  Depósito  ").Value!.Value.ShouldBe("Depósito");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_description_is_valid_and_becomes_null(string? value)
    {
        var result = TransactionDescription.Create(value);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeNull();
    }

    [Fact]
    public void Description_is_limited_to_250_characters()
    {
        TransactionDescription.Create(new string('d', 250)).IsSuccess.ShouldBeTrue();
        TransactionDescription.Create(new string('d', 251)).Error.ShouldBe(TransactionErrors.DescriptionTooLong);
    }

    [Fact]
    public void Equality_is_by_value()
    {
        TransactionDescription.Create("Depósito").Value.ShouldBe(TransactionDescription.Create(" Depósito ").Value);
    }
}
