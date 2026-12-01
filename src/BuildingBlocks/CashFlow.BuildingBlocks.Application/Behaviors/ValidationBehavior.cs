using System.Text.Json;
using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Domain;
using FluentValidation;
using FluentValidation.Results;

namespace CashFlow.BuildingBlocks.Application.Behaviors;

public sealed class ValidationBehavior<TCommand, TResponse> : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    private readonly ICommandHandler<TCommand, TResponse> _inner;
    private readonly IEnumerable<IValidator<TCommand>> _validators;

    public ValidationBehavior(
        ICommandHandler<TCommand, TResponse> inner,
        IEnumerable<IValidator<TCommand>> validators)
    {
        _inner = inner;
        _validators = validators;
    }

    public async Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();
        foreach (var validator in _validators)
        {
            var result = await validator.ValidateAsync(command, cancellationToken);
            failures.AddRange(result.Errors);
        }

        if (failures.Count == 0)
        {
            return await _inner.HandleAsync(command, cancellationToken);
        }

        var details = failures
            .Select(f => new ErrorDetail(FieldNameOf(f.PropertyName), f.ErrorCode, f.ErrorMessage))
            .ToList();
        var summary = details
            .GroupBy(d => d.Field, StringComparer.Ordinal)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(d => d.Message))}");
        return Error.Validation("validation.failed", string.Join("; ", summary), details);
    }

    // O campo é reportado como o cliente o enviou (camelCase do JSON), não como a propriedade C#.
    private static string FieldNameOf(string propertyPath) =>
        string.Join('.', propertyPath.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
