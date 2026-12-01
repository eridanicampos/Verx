using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Application.Projections;
using CashFlow.Consolidation.Domain.Accounts;
using CashFlow.Consolidation.Domain.Shared;
using NSubstitute;

namespace CashFlow.Consolidation.UnitTests.Application;

public sealed class AccountOpenedProjectorTests
{
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IInboxRepository _inbox = Substitute.For<IInboxRepository>();
    private readonly IConsolidatedAccountRepository _accounts = Substitute.For<IConsolidatedAccountRepository>();
    private readonly AccountOpenedProjector _projector;

    public AccountOpenedProjectorTests()
    {
        _uow.InboxRepository.Returns(_inbox);
        _uow.ConsolidatedAccountRepository.Returns(_accounts);
        _uow.ExecuteInTransactionAsync(Arg.Any<Func<CancellationToken, Task<MessageOutcome>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<MessageOutcome>>>()(call.Arg<CancellationToken>()));
        _inbox.TryRegisterAsync(Arg.Any<Guid>(), AccountOpenedMessage.MessageType, Arg.Any<CancellationToken>()).Returns(true);
        _projector = new AccountOpenedProjector(_uow);
    }

    [Fact]
    public async Task Account_opened_registers_the_account_with_the_instant_in_utc()
    {
        var accountId = Guid.NewGuid();
        var openedAt = new DateTimeOffset(2026, 10, 29, 10, 0, 0, TimeSpan.FromHours(-3));

        var outcome = await _projector.ProjectAsync(Guid.NewGuid(), new AccountOpenedMessage(Guid.NewGuid(), accountId, openedAt), CancellationToken.None);

        outcome.ShouldBe(MessageOutcome.Processed);
        await _accounts.Received(1).UpsertAsync(
            Arg.Is<ConsolidatedAccount>(a =>
                a.AccountId == accountId && a.OpenedAt == openedAt && a.OpenedAt.Offset == TimeSpan.Zero && a.LastEntryAt == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Message_id_already_in_the_inbox_is_a_duplicate_and_changes_nothing()
    {
        _inbox.TryRegisterAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);

        var outcome = await _projector.ProjectAsync(
            Guid.NewGuid(),
            new AccountOpenedMessage(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UnixEpoch),
            CancellationToken.None);

        outcome.ShouldBe(MessageOutcome.Duplicate);
        await _accounts.DidNotReceiveWithAnyArgs().UpsertAsync(default!, default);
    }

    [Fact]
    public async Task Message_without_account_id_is_a_permanent_failure()
    {
        await Should.ThrowAsync<PermanentMessageException>(() => _projector.ProjectAsync(
            Guid.NewGuid(),
            new AccountOpenedMessage(Guid.NewGuid(), Guid.Empty, DateTimeOffset.UnixEpoch),
            CancellationToken.None));

        await _uow.DidNotReceiveWithAnyArgs().ExecuteInTransactionAsync<MessageOutcome>(default!, default);
    }
}
