using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class TransactionTypesTests
{
    [Theory]
    [InlineData("credit", TransactionType.Credit)]
    [InlineData("debit", TransactionType.Debit)]
    [InlineData(" DEBIT ", TransactionType.Debit)]
    public void Text_is_parsed_ignoring_case_and_surrounding_spaces(string value, TransactionType expected)
    {
        TransactionTypes.Parse(value).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("transfer")]
    [InlineData("1")]
    public void Unknown_type_is_rejected(string? value)
    {
        TransactionTypes.Parse(value).Error.ShouldBe(TransactionErrors.InvalidType);
    }

    [Fact]
    public void Code_is_the_lowercase_text_used_at_the_boundaries()
    {
        TransactionType.Credit.ToCode().ShouldBe("credit");
        TransactionType.Debit.ToCode().ShouldBe("debit");
    }
}
