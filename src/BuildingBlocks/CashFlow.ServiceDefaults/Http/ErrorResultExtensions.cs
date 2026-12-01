using CashFlow.BuildingBlocks.Domain;
using Microsoft.AspNetCore.Http;

namespace CashFlow.ServiceDefaults.Http;

public static class ErrorResultExtensions
{
    // Error -> ProblemDetails (RFC 9457): o código do erro vai no título e na extensão "code";
    // erros de validação agregados expõem os itens na extensão "errors".
    public static IResult ToProblem(this Error error)
    {
        var extensions = new Dictionary<string, object?>(StringComparer.Ordinal) { ["code"] = error.Code };
        if (error.Details.Count > 0)
        {
            extensions["errors"] = error.Details;
        }

        return TypedResults.Problem(
            title: error.Code,
            detail: error.Message,
            statusCode: StatusCodeOf(error.Type),
            extensions: extensions);
    }

    public static int StatusCodeOf(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError,
    };
}
