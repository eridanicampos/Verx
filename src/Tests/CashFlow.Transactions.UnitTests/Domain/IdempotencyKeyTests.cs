using CashFlow.Transactions.Domain.Transactions;

namespace CashFlow.Transactions.UnitTests.Domain;

public sealed class IdempotencyKeyTests
{
    [Theory]
    [InlineData("key-1")]
    [InlineData("0192f3a1-7c2e-7b1a-9f00-1a2b3c4d5e6f")]
    [InlineData("pedido:42_v1.0")]
    public void Accepts_letters_digits_and_the_allowed_separators(string value)
    {
        IdempotencyKey.Create(value).Value.Value.ShouldBe(value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_key_is_rejected(string? value)
    {
        IdempotencyKey.Create(value).Error.ShouldBe(TransactionErrors.IdempotencyKeyRequired);
    }

    [Fact]
    public void Key_is_limited_to_100_characters()
    {
        IdempotencyKey.Create(new string('k', 100)).IsSuccess.ShouldBeTrue();
        IdempotencyKey.Create(new string('k', 101)).Error.ShouldBe(TransactionErrors.IdempotencyKeyTooLong);
    }

    [Theory]
    [InlineData("chave com espaço")]
    [InlineData("chave/1")]
    [InlineData("ação")]
    public void Other_characters_are_rejected(string value)
    {
        IdempotencyKey.Create(value).Error.ShouldBe(TransactionErrors.IdempotencyKeyInvalid);
    }

    [Fact]
    public void Equality_is_by_value_and_case_sensitive()
    {
        IdempotencyKey.Create("key-1").Value.ShouldBe(IdempotencyKey.Create("key-1").Value);
        IdempotencyKey.Create("key-1").Value.ShouldNotBe(IdempotencyKey.Create("KEY-1").Value);
    }
}
