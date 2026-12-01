using CashFlow.BuildingBlocks.Domain;
using CashFlow.Transactions.Application.IntegrationEvents;
using CashFlow.Transactions.Domain.Accounts;
using CashFlow.Transactions.Domain.Shared;

namespace CashFlow.Transactions.Application.Accounts.Services;

public sealed class AccountService : IAccountService
{
    private readonly IUnitOfWork _uow;
    private readonly IOutbox _outbox;
    private readonly IPiiProtector _pii;
    private readonly TimeProvider _clock;

    public AccountService(IUnitOfWork uow, IOutbox outbox, IPiiProtector pii, TimeProvider clock)
    {
        _uow = uow;
        _outbox = outbox;
        _pii = pii;
        _clock = clock;
    }

    public async Task<Result<AccountDetails>> OpenAsync(
        HolderName holderName,
        Document document,
        OverdraftLimit overdraftLimit,
        CancellationToken cancellationToken)
    {
        var documentHash = _pii.BlindIndex(document.Value);
        if (await _uow.AccountRepository.ExistsByDocumentHashAsync(documentHash, cancellationToken))
        {
            return AccountErrors.DuplicateHolder;
        }

        var now = _clock.GetUtcNow();
        var account = Account.Open(
            Guid.CreateVersion7(now),
            holderName,
            _pii.Encrypt(document.Value),
            documentHash,
            overdraftLimit,
            now);

        _uow.AccountRepository.Add(account);
        _outbox.EnqueueEventsOf(account);

        try
        {
            await _uow.CommitAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            return AccountErrors.DuplicateHolder;
        }

        return new AccountDetails(account, document);
    }

    public async Task<Result<AccountDetails>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await _uow.AccountRepository.GetByIdAsync(id, cancellationToken);
        if (account is null)
        {
            return AccountErrors.NotFound;
        }

        var document = Document.Create(_pii.Decrypt(account.HolderDocument));
        return new AccountDetails(account, document.Value);
    }
}
