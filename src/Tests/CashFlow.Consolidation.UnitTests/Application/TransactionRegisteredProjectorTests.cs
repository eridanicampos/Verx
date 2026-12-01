using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Application.Projections;
using CashFlow.Consolidation.Domain.Accounts;
using CashFlow.Consolidation.Domain.Balances;
using CashFlow.Consolidation.Domain.Ledger;
using CashFlow.Consolidation.Domain.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace CashFlow.Consolidation.UnitTests.Application;

public sealed class TransactionRegisteredProjectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset OccurredAt = new(2026, 10, 29, 11, 0, 0, TimeSpan.Zero);

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IInboxRepository _inbox = Substitute.For<IInboxRepository>();
    private readonly ILedgerEntryRepository _ledger = Substitute.For<ILedgerEntryRepository>();
    private readonly IDailyBalanceRepository _daily = Substitute.For<IDailyBalanceRepository>();
    private readonly IConsolidatedAccountRepository _accounts = Substitute.For<IConsolidatedAccountRepository>();
    private readonly TransactionRegisteredProjector _projector;

    public TransactionRegisteredProjectorTests()
    {
        _uow.InboxRepository.Returns(_inbox);
        _uow.LedgerEntryRepository.Returns(_ledger);
        _uow.DailyBalanceRepository.Returns(_daily);
        _uow.ConsolidatedAccountRepository.Returns(_accounts);

        // A unidade de trabalho real abre a transação e executa o bloco; aqui só o bloco interessa.
        _uow.ExecuteInTransactionAsync(Arg.Any<Func<CancellationToken, Task<MessageOutcome>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<MessageOutcome>>>()(call.Arg<CancellationToken>()));

        _inbox.TryRegisterAsync(Arg.Any<Guid>(), TransactionRegisteredMessage.MessageType, Arg.Any<CancellationToken>()).Returns(true);
        _ledger.TryAddAsync(Arg.Any<LedgerEntry>(), Arg.Any<CancellationToken>()).Returns(true);

        _projector = new TransactionRegisteredProjector(_uow, new FakeTimeProvider(Now), NullLogger<TransactionRegisteredProjector>.Instance);
    }

    private static TransactionRegisteredMessage Message(string type = "credit", decimal amount = 10m, string currency = "BRL") =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), type, amount, currency, OccurredAt);

    [Fact]
    public async Task New_message_is_recorded_in_ledger_daily_balance_and_account()
    {
        var messageId = Guid.NewGuid();
        var message = Message("credit", 150.75m);

        var outcome = await _projector.ProjectAsync(messageId, message, CancellationToken.None);

        outcome.ShouldBe(MessageOutcome.Processed);
        Received.InOrder(() =>
        {
            _inbox.TryRegisterAsync(messageId, TransactionRegisteredMessage.MessageType, Arg.Any<CancellationToken>());
            _ledger.TryAddAsync(
                Arg.Is<LedgerEntry>(e =>
                    e.TransactionId == message.TransactionId
                    && e.AccountId == message.AccountId
                    && e.SignedAmount == 150.75m
                    && e.OccurredAt == OccurredAt
                    && e.ProjectedAt == Now),
                Arg.Any<CancellationToken>());
            _daily.ApplyAsync(Arg.Is<LedgerEntry>(e => e.TransactionId == message.TransactionId), Now, Arg.Any<CancellationToken>());
            _accounts.UpsertAsync(
                Arg.Is<ConsolidatedAccount>(a => a.AccountId == message.AccountId && a.LastEntryAt == OccurredAt),
                Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Debit_is_projected_as_negative_amount()
    {
        await _projector.ProjectAsync(Guid.NewGuid(), Message("debit", 30m), CancellationToken.None);

        await _ledger.Received(1).TryAddAsync(Arg.Is<LedgerEntry>(e => e.SignedAmount == -30m), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Message_id_already_in_the_inbox_is_a_duplicate_and_changes_nothing()
    {
        _inbox.TryRegisterAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var outcome = await _projector.ProjectAsync(Guid.NewGuid(), Message(), CancellationToken.None);

        outcome.ShouldBe(MessageOutcome.Duplicate);
        await _ledger.DidNotReceiveWithAnyArgs().TryAddAsync(default!, default);
        await _daily.DidNotReceiveWithAnyArgs().ApplyAsync(default!, default, default);
    }

    [Fact]
    public async Task Transaction_already_in_the_ledger_is_not_counted_twice_even_with_a_new_message_id()
    {
        _ledger.TryAddAsync(Arg.Any<LedgerEntry>(), Arg.Any<CancellationToken>()).Returns(false);

        var outcome = await _projector.ProjectAsync(Guid.NewGuid(), Message(), CancellationToken.None);

        outcome.ShouldBe(MessageOutcome.Duplicate);
        await _daily.DidNotReceiveWithAnyArgs().ApplyAsync(default!, default, default);
        await _accounts.DidNotReceiveWithAnyArgs().UpsertAsync(default!, default);
    }

    [Theory]
    [InlineData("transfer", 10, "BRL", "Tipo de lançamento desconhecido: transfer.")]
    [InlineData("credit", 0, "BRL", "Valor inválido: 0.")]
    [InlineData("credit", 10, "USD", "Moeda não suportada: USD.")]
    public async Task Message_that_violates_a_domain_rule_is_a_permanent_failure_and_opens_no_transaction(
        string type,
        decimal amount,
        string currency,
        string expectedMessage)
    {
        var exception = await Should.ThrowAsync<PermanentMessageException>(() =>
            _projector.ProjectAsync(Guid.NewGuid(), Message(type, amount, currency), CancellationToken.None));

        exception.Message.ShouldBe(expectedMessage);
        await _uow.DidNotReceiveWithAnyArgs().ExecuteInTransactionAsync<MessageOutcome>(default!, default);
    }
}
