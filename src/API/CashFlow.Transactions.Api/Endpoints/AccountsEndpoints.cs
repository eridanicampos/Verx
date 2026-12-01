using CashFlow.BuildingBlocks.Application.Messaging;
using CashFlow.ServiceDefaults.Http;
using CashFlow.Transactions.Api.Configuration;
using CashFlow.Transactions.Api.Contracts;
using CashFlow.Transactions.Application.Accounts.Commands.OpenAccount;
using CashFlow.Transactions.Application.Accounts.Queries.GetAccountById;
using CashFlow.Transactions.Application.Contracts.Accounts;
using Microsoft.AspNetCore.Mvc;

namespace CashFlow.Transactions.Api.Endpoints;

internal static class AccountsEndpoints
{
    public static IEndpointRouteBuilder MapAccountsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/accounts").WithTags("Lançamentos");

        group.MapPost(string.Empty, OpenAsync)
            .RequireAuthorization(AuthorizationPolicies.Write)
            .RequireRateLimiting(RateLimitingSetup.WritesPolicy)
            .WithName("OpenAccount")
            .WithSummary("Abre uma conta para um titular")
            .Produces<AccountResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/{accountId:guid}", GetByIdAsync)
            .RequireAuthorization(AuthorizationPolicies.Read)
            .WithName("GetAccount")
            .WithSummary("Consulta a conta e o saldo transacional (fonte da verdade)")
            .Produces<AccountResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> OpenAsync(
        [FromBody] OpenAccountRequest request,
        ICommandHandler<OpenAccountCommand, AccountResponse> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new OpenAccountCommand(request.HolderName, request.HolderDocument, request.OverdraftLimit),
            cancellationToken);

        return result.IsSuccess
            ? TypedResults.Created($"/api/v1/accounts/{result.Value.Id}", result.Value)
            : result.Error!.ToProblem();
    }

    private static async Task<IResult> GetByIdAsync(
        Guid accountId,
        IQueryHandler<GetAccountByIdQuery, AccountResponse> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetAccountByIdQuery(accountId), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error!.ToProblem();
    }
}
