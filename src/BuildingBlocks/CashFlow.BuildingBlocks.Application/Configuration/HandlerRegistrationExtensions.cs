using CashFlow.BuildingBlocks.Application.Behaviors;
using CashFlow.BuildingBlocks.Application.Messaging;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CashFlow.BuildingBlocks.Application.Configuration;

public static class HandlerRegistrationExtensions
{
    // Todo comando passa pelo ValidationBehavior antes de chegar ao handler.
    public static IServiceCollection AddCommandHandler<TCommand, TResponse, THandler>(this IServiceCollection services)
        where TCommand : ICommand<TResponse>
        where THandler : class, ICommandHandler<TCommand, TResponse>
    {
        services.AddScoped<THandler>();
        services.AddScoped<ICommandHandler<TCommand, TResponse>>(sp => new ValidationBehavior<TCommand, TResponse>(
            sp.GetRequiredService<THandler>(),
            sp.GetServices<IValidator<TCommand>>()));
        return services;
    }

    public static IServiceCollection AddQueryHandler<TQuery, TResponse, THandler>(this IServiceCollection services)
        where TQuery : IQuery<TResponse>
        where THandler : class, IQueryHandler<TQuery, TResponse>
    {
        services.AddScoped<IQueryHandler<TQuery, TResponse>, THandler>();
        return services;
    }
}
