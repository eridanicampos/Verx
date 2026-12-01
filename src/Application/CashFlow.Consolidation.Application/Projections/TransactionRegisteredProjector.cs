using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Domain.Accounts;
using CashFlow.Consolidation.Domain.Ledger;
using CashFlow.Consolidation.Domain.Shared;
using Microsoft.Extensions.Logging;

namespace CashFlow.Consolidation.Application.Projections;

public sealed partial class TransactionRegisteredProjector : IMessageProjector<TransactionRegisteredMessage>
{
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;
    private readonly ILogger<TransactionRegisteredProjector> _logger;

    public TransactionRegisteredProjector(IUnitOfWork uow, TimeProvider clock, ILogger<TransactionRegisteredProjector> logger)
    {
        _uow = uow;
        _clock = clock;
        _logger = logger;
    }

    public async Task<MessageOutcome> ProjectAsync(Guid messageId, TransactionRegisteredMessage message, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();

        // Mensagem que viola uma regra do domínio nunca será válida: não adianta tentar de novo.
        var created = LedgerEntry.Create(
            message.TransactionId,
            message.AccountId,
            message.Type,
            message.Amount,
            message.Currency,
            message.OccurredAt,
            now);
        if (created.IsFailure)
        {
            throw new PermanentMessageException(created.Error!.Message);
        }

        var entry = created.Value;
        return await _uow.ExecuteInTransactionAsync(
            async ct =>
            {
                if (!await _uow.InboxRepository.TryRegisterAsync(messageId, TransactionRegisteredMessage.MessageType, ct))
                {
                    LogDuplicate(_logger, messageId);
                    return MessageOutcome.Duplicate;
                }

                if (!await _uow.LedgerEntryRepository.TryAddAsync(entry, ct))
                {
                    LogDuplicate(_logger, messageId);
                    return MessageOutcome.Duplicate;
                }

                await _uow.DailyBalanceRepository.ApplyAsync(entry, now, ct);
                await _uow.ConsolidatedAccountRepository.UpsertAsync(ConsolidatedAccount.TouchedBy(entry), ct);
                return MessageOutcome.Processed;
            },
            cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Mensagem {MessageId} já processada; ignorada (idempotência)")]
    private static partial void LogDuplicate(ILogger logger, Guid messageId);
}
