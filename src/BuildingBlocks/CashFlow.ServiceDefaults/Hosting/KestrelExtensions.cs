using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace CashFlow.ServiceDefaults.Hosting;

public static class KestrelExtensions
{
    public static WebApplicationBuilder ConfigureHardenedKestrel(this WebApplicationBuilder builder, long maxRequestBodyBytes)
    {
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = maxRequestBodyBytes;
        });
        return builder;
    }
}
