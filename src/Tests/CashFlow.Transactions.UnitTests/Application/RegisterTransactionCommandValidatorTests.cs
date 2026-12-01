using CashFlow.Transactions.Application.Transactions.Commands.RegisterTransaction;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class RegisterTransactionCommandValidatorTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private readonly RegisterTransactionCommandValidator _validator = new();

    [Fact]
    public void Valid_command_has_no_failures()
    {
        _validator.Validate(new RegisterTransactionCommand(AccountId, "credit", 10m, null, "key-1")).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("transfer", 10, "ok", "key-1", "Type", "transaction.invalid_type")]
    [InlineData(null, 10, "ok", "key-1", "Type", "transaction.invalid_type")]
    [InlineData("credit", 0, "ok", "key-1", "Amount", "transaction.invalid_amount")]
    [InlineData("credit", 10000000.01, "ok", "key-1", "Amount", "transaction.amount_exceeds_limit")]
    [InlineData("credit", 0.001, "ok", "key-1", "Amount", "money.invalid_scale")]
    [InlineData("credit", 10, "ok", null, "IdempotencyKey", "idempotency.key_required")]
    [InlineData("credit", 10, "ok", "chave com espaço", "IdempotencyKey", "idempotency.key_invalid")]
    public void Each_rule_is_delegated_to_its_value_object(
        string? type,
        decimal amount,
        string? description,
        string? key,
        string expectedProperty,
        string expectedCode)
    {
        var result = _validator.Validate(new RegisterTransactionCommand(AccountId, type, amount, description, key));

        var failure = result.Errors.ShouldHaveSingleItem();
        failure.PropertyName.ShouldBe(expectedProperty);
        failure.ErrorCode.ShouldBe(expectedCode);
    }

    [Fact]
    public void Too_long_description_and_key_are_reported()
    {
        var result = _validator.Validate(
            new RegisterTransactionCommand(AccountId, "debit", 10m, new string('d', 251), new string('k', 101)));

        result.Errors.Select(e => e.ErrorCode).ShouldBe(["transaction.description_too_long", "idempotency.key_too_long"]);
    }

    [Fact]
    public void All_violations_are_collected_at_once()
    {
        var result = _validator.Validate(new RegisterTransactionCommand(AccountId, "x", -1m, null, " "));

        result.Errors.Select(e => e.ErrorCode).ShouldBe(
            ["transaction.invalid_type", "transaction.invalid_amount", "idempotency.key_required"]);
    }
}
