using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusAI.Modules.PromptManagement.Domain.Repositories;
using NexusAI.Modules.PromptManagement.Infrastructure.Repositories;

namespace NexusAI.Modules.PromptManagement.Infrastructure;

public static class PromptManagementModuleExtensions
{
    public static IServiceCollection AddPromptManagementModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<Persistence.PromptManagementDbContext>();
        services.AddScoped<IPromptTemplateRepository, PromptTemplateRepository>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(Application.Handlers.CreatePromptTemplateCommandHandler).Assembly));

        return services;
    }
}
