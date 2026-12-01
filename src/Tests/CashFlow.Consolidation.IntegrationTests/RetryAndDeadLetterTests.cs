using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Application.Projections;
using CashFlow.Consolidation.IntegrationTests.Infrastructure;

namespace CashFlow.Consolidation.IntegrationTests;

public sealed class RetryAndDeadLetterTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private readonly FlakyDispatcher _flaky = new();
    private ConsolidationWorkerFactory _worker = null!;

    public RetryAndDeadLetterTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        _worker = new ConsolidationWorkerFactory(await _infra.CreateDatabaseAsync(), _infra.RabbitMqUri, _ => _flaky);
        await _worker.WaitForConsumerAsync();
    }

    public ValueTask DisposeAsync() => _worker.DisposeAsync();

    [Fact]
    public async Task Transient_failure_is_retried_then_dead_lettered_with_retry_count()
    {
        _flaky.FailuresBeforeSuccess = int.MaxValue;
        var messageId = Guid.NewGuid();

        await _worker.PublishAsync("transaction.registered.v1", Events.Transaction(Guid.NewGuid(), "credit", 10m), messageId);
        var dead = await _worker.WaitForDeadLetterAsync(TimeSpan.FromSeconds(15));

        dead.ShouldNotBeNull();
        dead.BasicProperties.MessageId.ShouldBe(messageId.ToString());
        dead.RetryCount().ShouldBe(ConsolidationWorkerFactory.MaxRetries);
        _flaky.Attempts.ShouldBe(ConsolidationWorkerFactory.MaxRetries + 1);
    }

    [Fact]
    public async Task Transient_failure_recovers_within_retry_budget()
    {
        _flaky.FailuresBeforeSuccess = 1;

        await _worker.PublishAsync("transaction.registered.v1", Events.Transaction(Guid.NewGuid(), "credit", 10m));
        await BrokerTestExtensions.EventuallyAsync(() => Task.FromResult(_flaky.Successes), s => s == 1);

        _flaky.Successes.ShouldBe(1);
        (await _worker.WaitForDeadLetterAsync(TimeSpan.FromSeconds(1))).ShouldBeNull();
    }

    private sealed class FlakyDispatcher : IMessageDispatcher
    {
        private int _attempts;
        private int _successes;

        public int FailuresBeforeSuccess { get; set; }

        public int Attempts => Volatile.Read(ref _attempts);

        public int Successes => Volatile.Read(ref _successes);

        public Task<MessageOutcome> DispatchAsync(Guid messageId, string? messageType, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _attempts) <= FailuresBeforeSuccess)
            {
                throw new TimeoutException("Banco indisponível (simulado).");
            }

            Interlocked.Increment(ref _successes);
            return Task.FromResult(MessageOutcome.Processed);
        }
    }
}
