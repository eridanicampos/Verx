using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Application.IntegrationEvents;
using CashFlow.Transactions.Domain.Transactions;
using CashFlow.Transactions.UnitTests.Support;
using NSubstitute;

namespace CashFlow.Transactions.UnitTests.Application;

public sealed class DomainEventOutboxExtensionsTests
{
    private readonly IOutbox _outbox = Substitute.For<IOutbox>();

    [Fact]
    public void Each_domain_event_becomes_its_published_contract_and_the_aggregate_is_cleared()
    {
        var account = Samples.OpenAccount(overdraft: 100);
        var debit = account.Register(Guid.NewGuid(), TransactionType.Debit, Samples.Amount(40m), null, Samples.Key(), Samples.Now.AddMinutes(5)).Value;

        _outbox.EnqueueEventsOf(account);

        _outbox.Received(1).Enqueue(Arg.Is<AccountOpenedV1>(e =>
            e.EventId != Guid.Empty && e.AccountId == account.Id && e.OccurredAt == Samples.Now));
        _outbox.Received(1).Enqueue(Arg.Is<TransactionRegisteredV1>(e =>
            e.EventId != Guid.Empty
            && e.TransactionId == debit.Id
            && e.AccountId == account.Id
            && e.Type == "debit"
            && e.Amount == 40m
            && e.Currency == "BRL"
            && e.OccurredAt == Samples.Now.AddMinutes(5)));
        account.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void Domain_event_without_published_contract_fails_loudly()
    {
        var aggregate = new AggregateWithUnmappedEvent();

        Should.Throw<InvalidOperationException>(() => _outbox.EnqueueEventsOf(aggregate));
    }

    private sealed record UnmappedEvent(DateTimeOffset OccurredAt) : IDomainEvent;

    private sealed class AggregateWithUnmappedEvent : AggregateRoot
    {
        public AggregateWithUnmappedEvent()
        {
            Raise(new UnmappedEvent(Samples.Now));
        }
    }
}
