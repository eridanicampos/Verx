using CashFlow.Transactions.Application.Transactions.Commands.RegisterTransaction;
using CashFlow.Transactions.Application.Transactions.Services;
using CashFlow.Transactions.Domain.Transactions;
using CashFlow.Transactions.UnitTests.Support;
using NSubstitute;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class RegisterTransactionCommandHandlerTests
{
    private readonly ITransactionService _service = Substitute.For<ITransactionService>();
    private readonly RegisterTransactionCommandHandler _handler;

    public RegisterTransactionCommandHandlerTests()
    {
        _handler = new RegisterTransactionCommandHandler(_service);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Builds_value_objects_from_raw_input_and_maps_the_response(bool replayed)
    {
        var account = Samples.OpenAccount();
        var transaction = Samples.Credit(account, 150.75m, "key-9");
        _service.RegisterAsync(
                account.Id,
                TransactionType.Credit,
                Samples.Amount(150.75m),
                Samples.Description("Depósito"),
                Samples.Key("key-9"),
                Arg.Any<CancellationToken>())
            .Returns(new TransactionRegistration(transaction, replayed));

        var result = await _handler.HandleAsync(
            new RegisterTransactionCommand(account.Id, " CREDIT ", 150.75m, " Depósito ", "key-9"),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Replayed.ShouldBe(replayed);
        result.Value.Transaction.Id.ShouldBe(transaction.Id);
        result.Value.Transaction.AccountId.ShouldBe(account.Id);
        result.Value.Transaction.Type.ShouldBe("credit");
        result.Value.Transaction.Amount.ShouldBe(150.75m);
        result.Value.Transaction.Description.ShouldBe("Depósito");
        result.Value.Transaction.BalanceAfter.ShouldBe(150.75m);
        result.Value.Transaction.OccurredAt.ShouldBe(transaction.OccurredAt);
    }

    [Theory]
    [InlineData("transfer", 10, "key-1", "transaction.invalid_type")]
    [InlineData("credit", 0, "key-1", "transaction.invalid_amount")]
    [InlineData("credit", 10, null, "idempotency.key_required")]
    public async Task Invalid_input_returns_the_domain_error_without_calling_the_service(
        string? type,
        decimal amount,
        string? key,
        string expectedCode)
    {
        var result = await _handler.HandleAsync(
            new RegisterTransactionCommand(Guid.NewGuid(), type, amount, null, key),
            CancellationToken.None);

        result.Error!.Code.ShouldBe(expectedCode);
        await _service.DidNotReceiveWithAnyArgs().RegisterAsync(default, default, default!, default, default!, default);
    }

    [Fact]
    public async Task Service_failure_is_propagated()
    {
        _service.RegisterAsync(
                Arg.Any<Guid>(),
                Arg.Any<TransactionType>(),
                Arg.Any<TransactionAmount>(),
                Arg.Any<TransactionDescription?>(),
                Arg.Any<IdempotencyKey>(),
                Arg.Any<CancellationToken>())
            .Returns(TransactionErrors.IdempotencyKeyReused);

        var result = await _handler.HandleAsync(
            new RegisterTransactionCommand(Guid.NewGuid(), "debit", 10m, null, "key-1"),
            CancellationToken.None);

        result.Error.ShouldBe(TransactionErrors.IdempotencyKeyReused);
    }
}
