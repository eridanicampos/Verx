using CashFlow.Identity.Api.Infrastructure;
using Microsoft.Extensions.Options;

namespace CashFlow.Identity.Api.Endpoints;

internal static class DiscoveryEndpoints
{
    private static readonly string[] SigningAlgorithms = ["RS256"];
    private static readonly string[] ResponseTypes = ["token"];
    private static readonly string[] SubjectTypes = ["public"];

    public static IEndpointRouteBuilder MapDiscoveryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/.well-known/openid-configuration", (IOptions<JwtOptions> options) =>
            {
                var o = options.Value;
                return Results.Ok(new Dictionary<string, object>
                {
                    ["issuer"] = o.Issuer,
                    ["jwks_uri"] = $"{o.PublicBaseUrl.TrimEnd('/')}/.well-known/jwks.json",
                    ["token_endpoint"] = $"{o.PublicBaseUrl.TrimEnd('/')}/auth/token",
                    ["id_token_signing_alg_values_supported"] = SigningAlgorithms,
                    ["response_types_supported"] = ResponseTypes,
                    ["subject_types_supported"] = SubjectTypes,
                });
            })
            .AllowAnonymous()
            .ExcludeFromDescription();

        app.MapGet("/.well-known/jwks.json", (SigningKeyProvider keys) =>
                Results.Ok(new { keys = new[] { keys.PublicJwk() } }))
            .AllowAnonymous()
            .ExcludeFromDescription();

        return app;
    }
}
