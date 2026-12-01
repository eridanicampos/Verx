using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.BuildingBlocks.Application.Pagination;
using CashFlow.ServiceDefaults.Http;
using CashFlow.Transactions.Api.Configuration;
using CashFlow.Transactions.Api.Contracts;
using CashFlow.Transactions.Application.Contracts.Transactions;
using CashFlow.Transactions.Application.Transactions.Commands.RegisterTransaction;
using CashFlow.Transactions.Application.Transactions.Queries.ListTransactions;
using Microsoft.AspNetCore.Mvc;

namespace CashFlow.Transactions.Api.Endpoints;

internal static class TransactionsEndpoints
{
    public const string IdempotencyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotency-Replayed";

    public static IEndpointRouteBuilder MapTransactionsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/accounts/{accountId:guid}/transactions").WithTags("Lançamentos");

        group.MapPost(string.Empty, RegisterAsync)
            .RequireAuthorization(AuthorizationPolicies.Write)
            .RequireRateLimiting(RateLimitingSetup.WritesPolicy)
            .WithName("RegisterTransaction")
            .WithSummary("Registra um crédito ou débito (idempotente via Idempotency-Key)")
            .Produces<TransactionResponse>(StatusCodes.Status201Created)
            .Produces<TransactionResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet(string.Empty, ListAsync)
            .RequireAuthorization(AuthorizationPolicies.Read)
            .WithName("ListTransactions")
            .WithSummary("Extrato de lançamentos da conta, do mais recente para o mais antigo, paginado por cursor")
            .Produces<PagedResult<TransactionResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> RegisterAsync(
        Guid accountId,
        [FromHeader(Name = IdempotencyHeader)] string? idempotencyKey,
        [FromBody] RegisterTransactionRequest request,
        ICommandHandler<RegisterTransactionCommand, RegisterTransactionResponse> handler,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        var command = new RegisterTransactionCommand(accountId, request.Type, request.Amount, request.Description, idempotencyKey);

        var result = await handler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error!.ToProblem();
        }

        var response = result.Value;
        http.Response.Headers[ReplayedHeader] = response.Replayed ? "true" : "false";
        return response.Replayed
            ? TypedResults.Ok(response.Transaction)
            : TypedResults.Created($"/api/v1/accounts/{accountId}/transactions/{response.Transaction.Id}", response.Transaction);
    }

    private static async Task<IResult> ListAsync(
        Guid accountId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        int? pageSize,
        string? cursor,
        IQueryHandler<ListTransactionsQuery, PagedResult<TransactionResponse>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListTransactionsQuery(accountId, from, to, pageSize, cursor), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }
}
