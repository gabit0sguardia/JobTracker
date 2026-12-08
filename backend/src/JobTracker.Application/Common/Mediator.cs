using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace JobTracker.Application.Common;

/// <summary>Marker for a message that returns a response.</summary>
public interface IRequest<TResponse>;

/// <summary>Handler for a request/response pair.</summary>
public interface IRequestHandler<in TRequest, TResponse> where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Minimal, license-free MediatR alternative: dispatches requests to registered
/// handlers resolved from the DI container. Covers command/query dispatch needs
/// of this codebase without a commercial dependency.
/// </summary>
public interface IMediator
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}

public sealed class Mediator(IServiceProvider provider) : IMediator
{
    private static readonly ConcurrentDictionary<Type, Type> HandlerTypes = new();

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var requestType = request.GetType();
        var handlerType = HandlerTypes.GetOrAdd(requestType,
            static rt => typeof(IRequestHandler<,>).MakeGenericType(rt, typeof(TResponse)));
        dynamic handler = provider.GetRequiredService(handlerType);
        return (Task<TResponse>)handler.Handle((dynamic)request, cancellationToken);
    }
}

public static class MediatorServiceCollectionExtensions
{
    /// <summary>Registers IMediator and all IRequestHandler implementations found in the given assemblies.</summary>
    public static IServiceCollection AddMediator(this IServiceCollection services, params System.Reflection.Assembly[] assemblies)
    {
        services.AddScoped<IMediator, Mediator>();
        foreach (var assembly in assemblies)
        {
            var handlerInterfaces = assembly.GetTypes()
                .Where(t => !t.IsAbstract && !t.IsInterface)
                .SelectMany(t => t.GetInterfaces(), (t, i) => (t, i))
                .Where(x => x.i.IsGenericType && x.i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>));
            foreach (var (impl, iface) in handlerInterfaces)
                services.AddTransient(iface, impl);
        }
        return services;
    }
}
