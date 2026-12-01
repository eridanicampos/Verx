using System.Text;
using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Application.Projections;
using NSubstitute;

namespace CashFlow.Consolidation.UnitTests.Application;

public sealed class MessageDispatcherTests
{
    private readonly IMessageProjector<TransactionRegisteredMessage> _transactions = Substitute.For<IMessageProjector<TransactionRegisteredMessage>>();
    private readonly IMessageProjector<AccountOpenedMessage> _accounts = Substitute.For<IMessageProjector<AccountOpenedMessage>>();
    private readonly MessageDispatcher _dispatcher;

    public MessageDispatcherTests()
    {
        _dispatcher = new MessageDispatcher(_transactions, _accounts);
    }

    private static byte[] Utf8(string json) => Encoding.UTF8.GetBytes(json);

    [Fact]
    public async Task Transaction_registered_is_deserialized_and_routed_to_its_projector()
    {
        var messageId = Guid.NewGuid();
        var body = Utf8("""{"eventId":"0192f3a1-7c2e-7b1a-9f00-1a2b3c4d5e6f","transactionId":"0192f3a1-7c2e-7b1a-9f00-aaaaaaaaaaaa","accountId":"0192f3a1-0000-7000-8000-bbbbbbbbbbbb","type":"debit","amount":30,"currency":"BRL","occurredAt":"2026-10-29T13:45:10Z"}""");
        _transactions.ProjectAsync(messageId, Arg.Any<TransactionRegisteredMessage>(), Arg.Any<CancellationToken>()).Returns(MessageOutcome.Processed);

        var outcome = await _dispatcher.DispatchAsync(messageId, TransactionRegisteredMessage.MessageType, body, CancellationToken.None);

        outcome.ShouldBe(MessageOutcome.Processed);
        await _transactions.Received(1).ProjectAsync(
            messageId,
            Arg.Is<TransactionRegisteredMessage>(m =>
                m.TransactionId == Guid.Parse("0192f3a1-7c2e-7b1a-9f00-aaaaaaaaaaaa") && m.Type == "debit" && m.Amount == 30m && m.Currency == "BRL"),
            Arg.Any<CancellationToken>());
        await _accounts.DidNotReceiveWithAnyArgs().ProjectAsync(default, default!, default);
    }

    [Fact]
    public async Task Account_opened_is_deserialized_and_routed_to_its_projector()
    {
        var messageId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var body = Utf8($$"""{"eventId":"{{Guid.NewGuid()}}","accountId":"{{accountId}}","occurredAt":"2026-10-29T10:00:00-03:00"}""");
        _accounts.ProjectAsync(messageId, Arg.Any<AccountOpenedMessage>(), Arg.Any<CancellationToken>()).Returns(MessageOutcome.Duplicate);

        var outcome = await _dispatcher.DispatchAsync(messageId, AccountOpenedMessage.MessageType, body, CancellationToken.None);

        outcome.ShouldBe(MessageOutcome.Duplicate);
        await _accounts.Received(1).ProjectAsync(messageId, Arg.Is<AccountOpenedMessage>(m => m.AccountId == accountId), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("null")]
    public async Task Malformed_or_empty_payload_is_a_permanent_failure(string body)
    {
        await Should.ThrowAsync<PermanentMessageException>(() =>
            _dispatcher.DispatchAsync(Guid.NewGuid(), TransactionRegisteredMessage.MessageType, Utf8(body), CancellationToken.None));

        await _transactions.DidNotReceiveWithAnyArgs().ProjectAsync(default, default!, default);
    }

    [Theory]
    [InlineData("something.v9")]
    [InlineData(null)]
    public async Task Unknown_message_type_is_a_permanent_failure(string? messageType)
    {
        await Should.ThrowAsync<PermanentMessageException>(() =>
            _dispatcher.DispatchAsync(Guid.NewGuid(), messageType, Utf8("{}"), CancellationToken.None));
    }
}
