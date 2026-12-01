namespace CashFlow.BuildingBlocks.Domain;

public sealed record Error(string Code, string Message, ErrorType Type)
{
    // Preenchido apenas em erros de validação agregados (um item por regra violada).
    public IReadOnlyList<ErrorDetail> Details { get; init; } = [];

    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);

    public static Error Validation(string code, string message, IReadOnlyList<ErrorDetail> details) =>
        new(code, message, ErrorType.Validation) { Details = details };

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error BusinessRule(string code, string message) => new(code, message, ErrorType.BusinessRule);
}
