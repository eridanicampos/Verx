using CashFlow.Transactions.Application.Accounts.Commands.OpenAccount;
using CashFlow.Transactions.Application.Accounts.Services;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.UnitTests.Support;
using NSubstitute;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class OpenAccountCommandHandlerTests
{
    private readonly IAccountService _service = Substitute.For<IAccountService>();
    private readonly OpenAccountCommandHandler _handler;

    public OpenAccountCommandHandlerTests()
    {
        _handler = new OpenAccountCommandHandler(_service);
    }

    [Fact]
    public async Task Builds_value_objects_from_raw_input_and_maps_the_response_with_masked_document()
    {
        var account = Samples.OpenAccount(overdraft: 100);
        var document = Document.Create("12345678909").Value;
        _service.OpenAsync(
                Arg.Is<HolderName>(n => n.Value == "Maria"),
                Arg.Is<Document>(d => d.Value == "12345678909"),
                Arg.Is<OverdraftLimit>(l => l.Value.Amount == 100m),
                Arg.Any<CancellationToken>())
            .Returns(new AccountDetails(account, document));

        var result = await _handler.HandleAsync(new OpenAccountCommand(" Maria ", "123.456.789-09", 100m), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Id.ShouldBe(account.Id);
        result.Value.HolderName.ShouldBe("Maria");
        result.Value.HolderDocumentMasked.ShouldBe("*********09");
        result.Value.Balance.ShouldBe(0m);
        result.Value.OverdraftLimit.ShouldBe(100m);
        result.Value.Status.ShouldBe("Active");
        result.Value.CreatedAt.ShouldBe(account.CreatedAt);
    }

    [Theory]
    [InlineData(null, "12345678909", 0, "account.holder_name_required")]
    [InlineData("Maria", "123", 0, "account.invalid_document")]
    [InlineData("Maria", "12345678909", -1, "account.invalid_overdraft")]
    public async Task Invalid_input_returns_the_domain_error_without_calling_the_service(
        string? name,
        string? document,
        decimal overdraft,
        string expectedCode)
    {
        var result = await _handler.HandleAsync(new OpenAccountCommand(name, document, overdraft), CancellationToken.None);

        result.Error!.Code.ShouldBe(expectedCode);
        await _service.DidNotReceiveWithAnyArgs().OpenAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Service_failure_is_propagated()
    {
        _service.OpenAsync(Arg.Any<HolderName>(), Arg.Any<Document>(), Arg.Any<OverdraftLimit>(), Arg.Any<CancellationToken>())
            .Returns(AccountErrors.DuplicateHolder);

        var result = await _handler.HandleAsync(new OpenAccountCommand("Maria", "12345678909", 0m), CancellationToken.None);

        result.Error.ShouldBe(AccountErrors.DuplicateHolder);
    }
}
