using CashFlow.Identity.Api.Application;
using CashFlow.Identity.Api.Domain;
using CashFlow.Identity.Api.Infrastructure;
using CashFlow.ServiceDefaults.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CashFlow.Identity.Api.Configuration;

internal static class DependencyInjectionConfig
{
    public static IServiceCollection AddIdentityServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Identity")
            ?? throw new InvalidOperationException("ConnectionStrings:Identity não configurada.");

        services.AddDbContext<IdentityDbContext>(o => o.UseNpgsql(
            connectionString,
            npgsql =>
            {
                npgsql.MigrationsHistoryTable("__ef_migrations_history", IdentityDbContext.Schema);
                npgsql.EnableRetryOnFailure(3);
            }));

        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SigningKeyProvider>();
        services.AddSingleton<TokenService>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AuthService>();

        services.AddHealthChecks().AddDbContextCheck<IdentityDbContext>("postgres", tags: [HealthEndpointExtensions.ReadyTag]);

        return services;
    }
}
