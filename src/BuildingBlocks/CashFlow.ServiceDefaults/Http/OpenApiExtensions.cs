using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Scalar.AspNetCore;

namespace CashFlow.ServiceDefaults.Http;

public static class OpenApiExtensions
{
    // Documento OpenAPI e interface Scalar ficam expostos somente em Development.
    public static WebApplication MapOpenApiInDevelopment(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
            app.MapScalarApiReference().AllowAnonymous();
        }

        return app;
    }
}
