using Microsoft.AspNetCore.Builder;

namespace CashFlow.ServiceDefaults.Security;

public static class SecurityHeadersExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, Action<SecurityHeadersOptions>? configure = null)
    {
        var options = new SecurityHeadersOptions();
        configure?.Invoke(options);

        return app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";

            if (options.NoStore)
            {
                headers.CacheControl = "no-store";
            }

            if (options.ContentSecurityPolicy is not null)
            {
                headers.ContentSecurityPolicy = options.ContentSecurityPolicy;
            }

            if (options.PermissionsPolicy is not null)
            {
                headers["Permissions-Policy"] = options.PermissionsPolicy;
            }

            if (options.StrictTransportSecurity && context.Request.IsHttps)
            {
                headers.StrictTransportSecurity = "max-age=31536000; includeSubDomains";
            }

            await next();
        });
    }
}
