using CashFlow.Consolidation.Application.Messages;
using CashFlow.Consolidation.Domain.Accounts;
using CashFlow.Consolidation.Domain.Shared;

namespace CashFlow.Consolidation.Application.Projections;

public sealed class AccountOpenedProjector : IMessageProjector<AccountOpenedMessage>
{
    private readonly IUnitOfWork _uow;

    public AccountOpenedProjector(IUnitOfWork uow)
    {
        _uow = uow;
    }

    public async Task<MessageOutcome> ProjectAsync(Guid messageId, AccountOpenedMessage message, CancellationToken cancellationToken)
    {
        // Mensagem que viola uma regra do domínio nunca será válida: não adianta tentar de novo.
        var opened = ConsolidatedAccount.Open(message.AccountId, message.OccurredAt);
        if (opened.IsFailure)
        {
            throw new PermanentMessageException(opened.Error!.Message);
        }

        return await _uow.ExecuteInTransactionAsync(
            async ct =>
            {
                if (!await _uow.InboxRepository.TryRegisterAsync(messageId, AccountOpenedMessage.MessageType, ct))
                {
                    return MessageOutcome.Duplicate;
                }

                await _uow.ConsolidatedAccountRepository.UpsertAsync(opened.Value, ct);
                return MessageOutcome.Processed;
            },
            cancellationToken);
    }
}
