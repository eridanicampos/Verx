namespace CashFlow.BuildingBlocks.Domain;

public sealed record ErrorDetail(string Field, string Code, string Message);
