using CashFlow.BuildingBlocks.Application.Validation;
using CashFlow.Transactions.Domain.Transactions;
using FluentValidation;

namespace CashFlow.Transactions.Application.Transactions.Commands.RegisterTransaction;

public sealed class RegisterTransactionCommandValidator : AbstractValidator<RegisterTransactionCommand>
{
    public RegisterTransactionCommandValidator()
    {
        RuleFor(x => x.Type).MustBeValid(TransactionTypes.Parse);
        RuleFor(x => x.Amount).MustBeValid(TransactionAmount.Create);
        RuleFor(x => x.Description).MustBeValid(TransactionDescription.Create);
        RuleFor(x => x.IdempotencyKey).MustBeValid(IdempotencyKey.Create);
    }
}
