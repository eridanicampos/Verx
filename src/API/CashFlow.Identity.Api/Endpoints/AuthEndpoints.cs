using CashFlow.Identity.Api.Application;
using CashFlow.Identity.Api.Configuration;
using CashFlow.Identity.Api.Contracts;

namespace CashFlow.Identity.Api.Endpoints;

internal static class AuthEndpoints
{
    public const string RefreshCookie = "cf_refresh";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Autenticação").AllowAnonymous();

        group.MapPost("/token", IssueTokenAsync)
            .RequireRateLimiting(RateLimitingSetup.LoginPolicy)
            .WithName("IssueToken")
            .WithSummary("Autentica com usuário e senha e emite access token (JWT RS256) + refresh token");

        group.MapPost("/refresh", RefreshTokenAsync)
            .RequireRateLimiting(RateLimitingSetup.LoginPolicy)
            .WithName("RefreshToken")
            .WithSummary("Rotaciona o refresh token. Reuso de token antigo revoga toda a sessão.");

        group.MapPost("/revoke", RevokeTokenAsync)
            .WithName("RevokeToken")
            .WithSummary("Logout: revoga a cadeia de refresh tokens");

        return app;
    }

    private static async Task<IResult> IssueTokenAsync(
        TokenRequest request,
        AuthService auth,
        HttpContext http,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var result = await auth.LoginAsync(request.Username, request.Password, ClientIp(http), cancellationToken);
        return ToHttp(result, request.UseCookie, http, clock);
    }

    private static async Task<IResult> RefreshTokenAsync(
        RefreshRequest request,
        AuthService auth,
        HttpContext http,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        // O token vem do corpo ou, na falta dele, do cookie HttpOnly; a resposta segue o mesmo canal.
        var token = request.RefreshToken ?? http.Request.Cookies[RefreshCookie];
        var useCookie = request.UseCookie || request.RefreshToken is null;

        var result = await auth.RefreshAsync(token, ClientIp(http), cancellationToken);
        return ToHttp(result, useCookie, http, clock);
    }

    private static async Task<IResult> RevokeTokenAsync(
        RefreshRequest request,
        AuthService auth,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await auth.RevokeAsync(request.RefreshToken ?? http.Request.Cookies[RefreshCookie], cancellationToken);

        http.Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTimeOffset.UnixEpoch));
        return Results.NoContent();
    }

    private static IResult ToHttp(AuthResult result, bool useCookie, HttpContext http, TimeProvider clock)
    {
        if (result.Tokens is null)
        {
            return result.Failure switch
            {
                AuthFailure.InvalidRequest => Problem(
                    "auth.invalid_request", StatusCodes.Status400BadRequest),
                AuthFailure.RefreshTokenRequired => Problem(
                    "auth.refresh_token_required", StatusCodes.Status400BadRequest),
                AuthFailure.LockedOut => Problem(
                    "auth.locked_out",
                    StatusCodes.Status423Locked,
                    "Conta temporariamente bloqueada por excesso de tentativas."),
                _ => Problem(
                    "auth.invalid_grant",
                    StatusCodes.Status401Unauthorized,
                    "Credenciais ou token inválidos."),
            };
        }

        var t = result.Tokens;
        if (useCookie)
        {
            http.Response.Cookies.Append(RefreshCookie, t.RefreshToken, CookieOptions(t.RefreshTokenExpiresAt));
        }

        http.Response.Headers.CacheControl = "no-store";
        var expiresIn = (int)Math.Max(0, (t.AccessTokenExpiresAt - clock.GetUtcNow()).TotalSeconds);
        return Results.Ok(new TokenResponse(t.AccessToken, "Bearer", expiresIn, useCookie ? null : t.RefreshToken, t.RefreshTokenExpiresAt));
    }

    // Mesmo formato das demais APIs: o código do erro vai no título e na extensão "code".
    private static IResult Problem(string code, int statusCode, string? detail = null) => Results.Problem(
        title: code,
        detail: detail,
        statusCode: statusCode,
        extensions: new Dictionary<string, object?>(StringComparer.Ordinal) { ["code"] = code });

    private static string? ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString();

    private static CookieOptions CookieOptions(DateTimeOffset expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/auth",
        Expires = expires,
        IsEssential = true,
    };
}
