using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusAI.SharedKernel.Application;

namespace NexusAI.Modules.Observability.Infrastructure;

public static class ObservabilityModuleExtensions
{
    public static IServiceCollection AddObservabilityModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(
                typeof(Application.Handlers.GetSystemHealthQueryHandler).Assembly);

            // Automatic OTel span per command/query — registered here so it covers
            // the Observability module; each other module registers it independently.
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ObservabilityMediatorBehavior<,>));
        });

        return services;
    }
}
