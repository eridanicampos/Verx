using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace CashFlow.ServiceDefaults.Configuration;

public static class SecretsConfigurationExtensions
{
    public const string DefaultSecretsPath = "/run/secrets";

    // Um arquivo por chave (Docker/Kubernetes secrets). SecretsPath relativo (launchSettings) é
    // resolvido a partir do content root do projeto.
    public static WebApplicationBuilder AddSecretsFromFiles(this WebApplicationBuilder builder)
    {
        var secretsPath = Path.GetFullPath(
            builder.Configuration["SecretsPath"] ?? DefaultSecretsPath,
            builder.Environment.ContentRootPath);
        builder.Configuration.AddKeyPerFile(secretsPath, optional: true, reloadOnChange: false);
        return builder;
    }
}
