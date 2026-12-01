using CashFlow.BuildingBlocks.Domain;
using FluentValidation;
using FluentValidation.Results;

namespace CashFlow.BuildingBlocks.Application.Validation;

public static class ValidationRuleExtensions
{
    // Delega a regra à fábrica de um Value Object: a regra vive no domínio e o validador apenas a
    // reaproveita, preservando o código e a mensagem do erro de domínio.
    public static IRuleBuilderOptionsConditions<T, TProperty> MustBeValid<T, TProperty>(
        this IRuleBuilder<T, TProperty> ruleBuilder,
        Func<TProperty, Result> factory) =>
        ruleBuilder.Custom((value, context) =>
        {
            var result = factory(value);
            if (result.IsFailure)
            {
                context.AddFailure(new ValidationFailure(context.PropertyPath, result.Error!.Message)
                {
                    ErrorCode = result.Error.Code,
                    AttemptedValue = value,
                });
            }
        });
}
