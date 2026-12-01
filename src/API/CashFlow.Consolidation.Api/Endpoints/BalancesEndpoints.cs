using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.Consolidation.Api.Configuration;
using CashFlow.Consolidation.Application.Balances.Queries.GetBalanceAt;
using CashFlow.Consolidation.Application.Balances.Queries.GetDailyBalances;
using CashFlow.Consolidation.Application.Contracts.Balances;
using CashFlow.ServiceDefaults.Http;

namespace CashFlow.Consolidation.Api.Endpoints;

internal static class BalancesEndpoints
{
    public static IEndpointRouteBuilder MapBalancesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/accounts/{accountId:guid}")
            .WithTags("Consolidado")
            .RequireAuthorization(AuthorizationPolicies.Read)
            .RequireRateLimiting(RateLimitingSetup.ReadsPolicy);

        group.MapGet("/balance", GetBalanceAtAsync)
            .WithName("GetBalanceAt")
            .WithSummary("Posição consolidada (saldo) da conta em um instante (padrão: agora)")
            .Produces<BalanceResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/daily-balances", GetDailyBalancesAsync)
            .WithName("GetDailyBalances")
            .WithSummary("Relatório de consolidado diário com saldo de fechamento, em ordem de data, paginado por cursor")
            .Produces<PagedResult<DailyBalanceResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetBalanceAtAsync(
        Guid accountId,
        DateTimeOffset? at,
        IQueryHandler<GetBalanceAtQuery, BalanceResponse> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetBalanceAtQuery(accountId, at), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }

    private static async Task<IResult> GetDailyBalancesAsync(
        Guid accountId,
        DateOnly from,
        DateOnly to,
        int? pageSize,
        string? cursor,
        IQueryHandler<GetDailyBalancesQuery, PagedResult<DailyBalanceResponse>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetDailyBalancesQuery(accountId, from, to, pageSize, cursor), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }
}
