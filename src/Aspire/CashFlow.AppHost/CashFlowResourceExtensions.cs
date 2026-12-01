using Aspire.Hosting.Dotnet;

namespace CashFlow.AppHost;

internal static class CashFlowResourceExtensions
{
    // Caminho do projeto relativo a src/. Os perfis de launchSettings apontam SecretsPath para secrets/dev, e
    // segredos por arquivo têm precedência sobre variáveis de ambiente; sem o perfil, toda a configuração do
    // serviço vem do AppHost.
    public static IResourceBuilder<DotnetProjectResource> AddCashFlowService(
        this IDistributedApplicationBuilder builder,
        string name,
        string project,
        int? port = null) =>
        builder.AddDotnetProject(name, $"../../{project}", options => options.ExcludeLaunchProfile = true)
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
            .WithHttpEndpoint(port: port)
            .WithHttpHealthCheck("/health/ready");

    // Os workers leem a seção RabbitMq campo a campo (HostName, Port, UserName, Password), não uma connection string.
    public static IResourceBuilder<DotnetProjectResource> WithRabbitMq(
        this IResourceBuilder<DotnetProjectResource> project,
        IResourceBuilder<RabbitMQServerResource> rabbitmq) =>
        project.WithEnvironment(context =>
        {
            var endpoint = rabbitmq.Resource.PrimaryEndpoint;
            context.EnvironmentVariables["RabbitMq__HostName"] = endpoint.Property(EndpointProperty.Host);
            context.EnvironmentVariables["RabbitMq__Port"] = endpoint.Property(EndpointProperty.Port);
            context.EnvironmentVariables["RabbitMq__UserName"] = rabbitmq.Resource.UserNameReference;
            context.EnvironmentVariables["RabbitMq__Password"] = rabbitmq.Resource.PasswordParameter;
        });
}
