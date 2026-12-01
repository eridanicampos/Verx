using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Application.IntegrationEvents;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Shared;
using CashFlow.Transactions.Domain.Transactions;
using Microsoft.Extensions.Logging;

namespace CashFlow.Transactions.Application.Transactions.Services;

// Orquestração do registro: idempotência, retentativa por concorrência otimista, outbox e commit.
// As regras do lançamento (saldo, limite, estado da conta) ficam em Account.Register.
public sealed partial class TransactionService : ITransactionService
{
    internal const int MaxConcurrencyAttempts = 5;

    private readonly IUnitOfWork _uow;
    private readonly IOutbox _outbox;
    private readonly TimeProvider _clock;
    private readonly ILogger<TransactionService> _logger;

    public TransactionService(IUnitOfWork uow, IOutbox outbox, TimeProvider clock, ILogger<TransactionService> logger)
    {
        _uow = uow;
        _outbox = outbox;
        _clock = clock;
        _logger = logger;
    }

    public async Task<Result<TransactionRegistration>> RegisterAsync(
        Guid accountId,
        TransactionType type,
        TransactionAmount amount,
        TransactionDescription? description,
        IdempotencyKey idempotencyKey,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxConcurrencyAttempts; attempt++)
        {
            var existing = await _uow.TransactionRepository.GetByIdempotencyKeyAsync(accountId, idempotencyKey, cancellationToken);
            if (existing is not null)
            {
                return existing.IsSameRequest(type, amount, description)
                    ? new TransactionRegistration(existing, Replayed: true)
                    : TransactionErrors.IdempotencyKeyReused;
            }

            var account = await _uow.AccountRepository.GetByIdAsync(accountId, cancellationToken);
            if (account is null)
            {
                return AccountErrors.NotFound;
            }

            var now = _clock.GetUtcNow();
            var registered = account.Register(Guid.CreateVersion7(now), type, amount, description, idempotencyKey, now);
            if (registered.IsFailure)
            {
                return registered.Error!;
            }

            var transaction = registered.Value;
            _uow.TransactionRepository.Add(transaction);
            _outbox.EnqueueEventsOf(account);

            try
            {
                await _uow.CommitAsync(cancellationToken);
                return new TransactionRegistration(transaction, Replayed: false);
            }
            catch (ConcurrencyConflictException)
            {
                LogConcurrencyRetry(_logger, accountId, attempt);
                _uow.Reset();
                await Task.Delay(Backoff(attempt), _clock, cancellationToken);
            }
            catch (UniqueConstraintException)
            {
                // Outra requisição com a mesma Idempotency-Key venceu a corrida: a próxima volta a encontra.
                _uow.Reset();
            }
        }

        return TransactionErrors.ConcurrencyExhausted;
    }

    public async Task<Result<PagedResult<Transaction>>> ListByAccountAsync(
        Guid accountId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        TransactionCursor? after = null;
        if (page.Cursor is not null)
        {
            if (!PageCursor.TryDecode(page.Cursor, out DateTimeOffset occurredAt, out Guid id))
            {
                return PaginationErrors.InvalidCursor;
            }

            after = new TransactionCursor(occurredAt, id);
        }

        if (await _uow.AccountRepository.GetByIdAsync(accountId, cancellationToken) is null)
        {
            return AccountErrors.NotFound;
        }

        var fetched = await _uow.TransactionRepository.ListByAccountAsync(
            accountId, from, to, after, page.PageSize + 1, cancellationToken);

        return PagedResult.FromOverfetch(fetched, page.PageSize, t => PageCursor.Encode(t.OccurredAt, t.Id));
    }

    private static TimeSpan Backoff(int attempt) =>
        TimeSpan.FromMilliseconds((5 * Math.Pow(2, attempt)) + Random.Shared.Next(0, 10));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Conflito de concorrência na conta {AccountId}, tentativa {Attempt}")]
    private static partial void LogConcurrencyRetry(ILogger logger, Guid accountId, int attempt);
}
