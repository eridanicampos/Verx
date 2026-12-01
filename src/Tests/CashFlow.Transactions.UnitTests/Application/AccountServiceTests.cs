using CashFlow.Transactions.Application.Accounts.Services;
using CashFlow.Transactions.Application.IntegrationEvents;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Shared;
using CashFlow.Transactions.UnitTests.Support;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class AccountServiceTests
{
    private static readonly HolderName Name = HolderName.Create("Maria").Value;
    private static readonly Document Cpf = Document.Create("123.456.789-09").Value;
    private static readonly OverdraftLimit Limit = OverdraftLimit.Create(100m).Value;

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IAccountRepository _accounts = Substitute.For<IAccountRepository>();
    private readonly IOutbox _outbox = Substitute.For<IOutbox>();
    private readonly IPiiProtector _pii = Substitute.For<IPiiProtector>();
    private readonly FakeTimeProvider _clock = new(Samples.Now);
    private readonly AccountService _service;

    public AccountServiceTests()
    {
        _uow.AccountRepository.Returns(_accounts);
        _pii.BlindIndex("12345678909").Returns("blind-index");
        _pii.Encrypt("12345678909").Returns("cipher-text");
        _service = new AccountService(_uow, _outbox, _pii, _clock);
    }

    [Fact]
    public async Task Opens_account_storing_only_the_protected_document()
    {
        var result = await _service.OpenAsync(Name, Cpf, Limit, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        var account = result.Value.Account;
        account.HolderName.ShouldBe(Name);
        account.HolderDocument.ShouldBe("cipher-text");
        account.HolderDocumentHash.ShouldBe("blind-index");
        account.OverdraftLimit.ShouldBe(Limit);
        account.CreatedAt.ShouldBe(Samples.Now);
        result.Value.Document.ShouldBe(Cpf);
        _accounts.Received(1).Add(account);
    }

    [Fact]
    public async Task Account_opened_event_goes_to_the_outbox_before_the_commit()
    {
        var result = await _service.OpenAsync(Name, Cpf, Limit, CancellationToken.None);

        var accountId = result.Value.Account.Id;
        Received.InOrder(() =>
        {
            _accounts.Add(Arg.Any<Account>());
            _outbox.Enqueue(Arg.Is<AccountOpenedV1>(e => e.AccountId == accountId && e.OccurredAt == Samples.Now));
            _uow.CommitAsync(Arg.Any<CancellationToken>());
        });
        result.Value.Account.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Document_already_registered_is_conflict_and_nothing_is_written()
    {
        _accounts.ExistsByDocumentHashAsync("blind-index", Arg.Any<CancellationToken>()).Returns(true);

        var result = await _service.OpenAsync(Name, Cpf, Limit, CancellationToken.None);

        result.Error.ShouldBe(AccountErrors.DuplicateHolder);
        _accounts.DidNotReceive().Add(Arg.Any<Account>());
        _outbox.DidNotReceiveWithAnyArgs().Enqueue<AccountOpenedV1>(default!);
        await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unique_violation_on_commit_is_conflict()
    {
        _uow.CommitAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new UniqueConstraintException("dup"));

        var result = await _service.OpenAsync(Name, Cpf, Limit, CancellationToken.None);

        result.Error.ShouldBe(AccountErrors.DuplicateHolder);
    }

    [Fact]
    public async Task Get_by_id_returns_the_account_with_the_decrypted_document()
    {
        var account = Samples.OpenAccount();
        _accounts.GetByIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(account);
        _pii.Decrypt(account.HolderDocument).Returns("12345678909");

        var result = await _service.GetByIdAsync(account.Id, CancellationToken.None);

        result.Value.Account.ShouldBeSameAs(account);
        result.Value.Document.ShouldBe(Cpf);
    }

    [Fact]
    public async Task Get_by_id_of_unknown_account_is_not_found()
    {
        var result = await _service.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        result.Error.ShouldBe(AccountErrors.NotFound);
        _pii.DidNotReceiveWithAnyArgs().Decrypt(default!);
    }
}
