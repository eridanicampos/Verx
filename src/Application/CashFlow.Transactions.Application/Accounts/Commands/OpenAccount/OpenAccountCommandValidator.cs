using CashFlow.BuildingBlocks.Application.Validation;
using CashFlow.Transactions.Domain.Accounts;
using FluentValidation;

namespace CashFlow.Transactions.Application.Accounts.Commands.OpenAccount;

public sealed class OpenAccountCommandValidator : AbstractValidator<OpenAccountCommand>
{
    public OpenAccountCommandValidator()
    {
        RuleFor(x => x.HolderName).MustBeValid(HolderName.Create);
        RuleFor(x => x.HolderDocument).MustBeValid(Document.Create);
        RuleFor(x => x.OverdraftLimit).MustBeValid(OverdraftLimit.Create);
    }
}
