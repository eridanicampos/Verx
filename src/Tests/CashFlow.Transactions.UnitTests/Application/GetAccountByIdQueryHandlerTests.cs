using CashFlow.Transactions.Application.Accounts.Queries.GetAccountById;
using CashFlow.Transactions.Application.Accounts.Services;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.UnitTests.Support;
using NSubstitute;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class GetAccountByIdQueryHandlerTests
{
    private readonly IAccountService _service = Substitute.For<IAccountService>();

    [Fact]
    public async Task Maps_the_account_to_the_response_with_masked_document()
    {
        var account = Samples.OpenAccount();
        Samples.Credit(account, 75.5m);
        _service.GetByIdAsync(account.Id, Arg.Any<CancellationToken>())
            .Returns(new AccountDetails(account, Document.Create("12345678000195").Value));

        var result = await new GetAccountByIdQueryHandler(_service).HandleAsync(new GetAccountByIdQuery(account.Id), CancellationToken.None);

        result.Value.Id.ShouldBe(account.Id);
        result.Value.Balance.ShouldBe(75.5m);
        result.Value.HolderDocumentMasked.ShouldBe("************95");
    }

    [Fact]
    public async Task Service_failure_is_propagated()
    {
        _service.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(AccountErrors.NotFound);

        var result = await new GetAccountByIdQueryHandler(_service).HandleAsync(new GetAccountByIdQuery(Guid.NewGuid()), CancellationToken.None);

        result.Error.ShouldBe(AccountErrors.NotFound);
    }
}
