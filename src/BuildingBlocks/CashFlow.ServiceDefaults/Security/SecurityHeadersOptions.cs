namespace CashFlow.ServiceDefaults.Security;

public sealed class SecurityHeadersOptions
{
    public const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

    public bool NoStore { get; set; }

    public string? ContentSecurityPolicy { get; set; }

    public string? PermissionsPolicy { get; set; }

    public bool StrictTransportSecurity { get; set; }

    // APIs de recursos só devolvem JSON: nada deve ser armazenado em cache nem carregar conteúdo ativo.
    public SecurityHeadersOptions ForJsonApi()
    {
        NoStore = true;
        ContentSecurityPolicy = ApiContentSecurityPolicy;
        return this;
    }
}
