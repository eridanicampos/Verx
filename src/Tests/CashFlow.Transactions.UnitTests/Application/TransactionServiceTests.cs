using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Application.IntegrationEvents;
using CashFlow.Transactions.Application.Transactions.Services;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Shared;
using CashFlow.Transactions.Domain.Transactions;
using CashFlow.Transactions.UnitTests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class TransactionServiceTests
{
    private static readonly Guid AccountId = Guid.NewGuid();
    private static readonly TransactionAmount Hundred = Samples.Amount(100m);
    private static readonly TransactionDescription? Deposit = Samples.Description("Depósito");
    private static readonly IdempotencyKey Key = Samples.Key();

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IAccountRepository _accounts = Substitute.For<IAccountRepository>();
    private readonly ITransactionRepository _transactions = Substitute.For<ITransactionRepository>();
    private readonly IOutbox _outbox = Substitute.For<IOutbox>();
    private readonly FakeTimeProvider _clock = new(Samples.Now);
    private readonly TransactionService _service;

    public TransactionServiceTests()
    {
        _uow.AccountRepository.Returns(_accounts);
        _uow.TransactionRepository.Returns(_transactions);

        // Cada tentativa recarrega a conta, como o repositório real faz depois de um Reset.
        _accounts.GetByIdAsync(AccountId, Arg.Any<CancellationToken>()).Returns(_ => Samples.OpenAccount(id: AccountId));
        _service = new TransactionService(_uow, _outbox, _clock, NullLogger<TransactionService>.Instance);
    }

    private Task<Result<TransactionRegistration>> RegisterAsync(
        TransactionType type = TransactionType.Credit,
        TransactionAmount? amount = null,
        Guid? accountId = null) =>
        _service.RegisterAsync(accountId ?? AccountId, type, amount ?? Hundred, Deposit, Key, CancellationToken.None);

    // O backoff entre tentativas espera no relógio falso: o teste o avança até a operação terminar.
    private async Task<Result<TransactionRegistration>> RegisterAdvancingClockAsync()
    {
        var task = RegisterAsync();
        while (!task.IsCompleted)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Yield();
        }

        return await task;
    }

    private static Transaction ExistingTransaction(decimal amount = 100m) =>
        Samples.Credit(Samples.OpenAccount(id: AccountId), amount);

    [Fact]
    public async Task Registers_transaction_and_enqueues_integration_event_before_the_commit()
    {
        var result = await RegisterAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Replayed.ShouldBeFalse();
        var transaction = result.Value.Transaction;
        transaction.AccountId.ShouldBe(AccountId);
        transaction.OccurredAt.ShouldBe(Samples.Now);
        transaction.BalanceAfter.Amount.ShouldBe(100m);
        Received.InOrder(() =>
        {
            _transactions.Add(transaction);
            _outbox.Enqueue(Arg.Is<TransactionRegisteredV1>(e =>
                e.TransactionId == transaction.Id
                && e.AccountId == AccountId
                && e.Type == "credit"
                && e.Amount == 100m
                && e.Currency == "BRL"
                && e.OccurredAt == Samples.Now));
            _uow.CommitAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Same_idempotency_key_and_payload_replays_original_result_without_new_effects()
    {
        var existing = ExistingTransaction();
        _transactions.GetByIdempotencyKeyAsync(AccountId, Key, Arg.Any<CancellationToken>()).Returns(existing);

        var result = await RegisterAsync();

        result.Value.Replayed.ShouldBeTrue();
        result.Value.Transaction.ShouldBeSameAs(existing);
        await _accounts.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
        _transactions.DidNotReceive().Add(Arg.Any<Transaction>());
        await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Same_idempotency_key_with_different_payload_is_conflict()
    {
        _transactions.GetByIdempotencyKeyAsync(AccountId, Key, Arg.Any<CancellationToken>()).Returns(ExistingTransaction(amount: 200m));

        var result = await RegisterAsync();

        result.Error.ShouldBe(TransactionErrors.IdempotencyKeyReused);
        await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Unknown_account_is_not_found()
    {
        var result = await RegisterAsync(accountId: Guid.NewGuid());

        result.Error.ShouldBe(AccountErrors.NotFound);
        await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Domain_rule_violation_is_returned_and_nothing_is_written()
    {
        var result = await RegisterAsync(TransactionType.Debit);

        result.Error.ShouldBe(AccountErrors.InsufficientFunds);
        _transactions.DidNotReceive().Add(Arg.Any<Transaction>());
        _outbox.DidNotReceiveWithAnyArgs().Enqueue<TransactionRegisteredV1>(default!);
        await _uow.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Concurrency_conflict_discards_the_attempt_and_retries_until_it_succeeds()
    {
        _uow.CommitAsync(Arg.Any<CancellationToken>()).Returns(
            _ => throw new ConcurrencyConflictException("conflito"),
            _ => throw new ConcurrencyConflictException("conflito"),
            _ => Task.CompletedTask);

        var result = await RegisterAdvancingClockAsync();

        result.IsSuccess.ShouldBeTrue();
        result.Value.Replayed.ShouldBeFalse();
        await _uow.Received(3).CommitAsync(Arg.Any<CancellationToken>());
        _uow.Received(2).Reset();
        await _accounts.Received(3).GetByIdAsync(AccountId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Concurrency_retries_are_bounded()
    {
        _uow.CommitAsync(Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new ConcurrencyConflictException("conflito"));

        var result = await RegisterAdvancingClockAsync();

        result.Error.ShouldBe(TransactionErrors.ConcurrencyExhausted);
        await _uow.Received(TransactionService.MaxConcurrencyAttempts).CommitAsync(Arg.Any<CancellationToken>());
        _uow.Received(TransactionService.MaxConcurrencyAttempts).Reset();
    }

    [Fact]
    public async Task Unique_violation_from_racing_duplicate_returns_the_winner_as_replay()
    {
        var winner = ExistingTransaction();
        _transactions.GetByIdempotencyKeyAsync(AccountId, Key, Arg.Any<CancellationToken>()).Returns((Transaction?)null, winner);
        _uow.CommitAsync(Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new UniqueConstraintException("dup"));

        var result = await RegisterAsync();

        result.Value.Replayed.ShouldBeTrue();
        result.Value.Transaction.ShouldBeSameAs(winner);
        await _uow.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        _uow.Received(1).Reset();
    }

    [Fact]
    public async Task Listing_fetches_one_extra_item_and_returns_the_cursor_of_the_last_item()
    {
        var account = Samples.OpenAccount(id: AccountId);
        var page = PageRequest.Create(2, null, 50, 200).Value;
        Transaction[] stored =
        [
            Samples.Credit(account, 3m, "k3", Samples.Now.AddMinutes(3)),
            Samples.Credit(account, 2m, "k2", Samples.Now.AddMinutes(2)),
            Samples.Credit(account, 1m, "k1", Samples.Now.AddMinutes(1)),
        ];
        _transactions.ListByAccountAsync(AccountId, null, null, null, 3, Arg.Any<CancellationToken>()).Returns(stored);

        var result = await _service.ListByAccountAsync(AccountId, null, null, page, CancellationToken.None);

        result.Value.Items.ShouldBe([stored[0], stored[1]]);
        result.Value.PageSize.ShouldBe(2);
        result.Value.HasMore.ShouldBeTrue();
        PageCursor.TryDecode(result.Value.NextCursor, out DateTimeOffset occurredAt, out Guid id).ShouldBeTrue();
        new TransactionCursor(occurredAt, id).ShouldBe(stored[1].Cursor);
    }

    [Fact]
    public async Task Listing_with_cursor_continues_after_the_decoded_position_within_the_period()
    {
        var from = Samples.Now.AddDays(-1);
        var to = Samples.Now.AddDays(1);
        var position = new TransactionCursor(Samples.Now, Guid.NewGuid());
        var page = PageRequest.Create(10, PageCursor.Encode(position.OccurredAt, position.Id), 50, 200).Value;
        _transactions.ListByAccountAsync(AccountId, from, to, position, 11, Arg.Any<CancellationToken>()).Returns([]);

        var result = await _service.ListByAccountAsync(AccountId, from, to, page, CancellationToken.None);

        result.Value.Items.ShouldBeEmpty();
        result.Value.HasMore.ShouldBeFalse();
        await _transactions.Received(1).ListByAccountAsync(AccountId, from, to, position, 11, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listing_with_invalid_cursor_is_rejected_before_any_query()
    {
        var page = PageRequest.Create(10, "cursor-inválido", 50, 200).Value;

        var result = await _service.ListByAccountAsync(AccountId, null, null, page, CancellationToken.None);

        result.Error.ShouldBe(PaginationErrors.InvalidCursor);
        await _accounts.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default);
        await _transactions.DidNotReceiveWithAnyArgs().ListByAccountAsync(default, default, default, default, default, default);
    }

    [Fact]
    public async Task Listing_of_unknown_account_is_not_found()
    {
        var page = PageRequest.Create(null, null, 50, 200).Value;

        var result = await _service.ListByAccountAsync(Guid.NewGuid(), null, null, page, CancellationToken.None);

        result.Error.ShouldBe(AccountErrors.NotFound);
    }
}
