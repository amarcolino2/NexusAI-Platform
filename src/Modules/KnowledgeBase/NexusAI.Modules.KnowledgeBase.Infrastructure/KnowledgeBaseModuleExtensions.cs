using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.KnowledgeBase.Application.Services;
using NexusAI.Modules.KnowledgeBase.Domain.Repositories;
using NexusAI.Modules.KnowledgeBase.Infrastructure.Repositories;
using NexusAI.Modules.KnowledgeBase.Infrastructure.Services;

namespace NexusAI.Modules.KnowledgeBase.Infrastructure;

public static class KnowledgeBaseModuleExtensions
{
    public static IServiceCollection AddKnowledgeBaseModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<Persistence.KnowledgeBaseDbContext>();
        services.AddScoped<IKnowledgeBaseRepository, KnowledgeBaseRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();

        // LocalStorageService implements both IStorageService AND IDocumentFileReader.
        // Register as the concrete type first, then map both interfaces to the same scoped instance.
        services.AddScoped<LocalStorageService>();
        services.AddScoped<IStorageService>(sp => sp.GetRequiredService<LocalStorageService>());
        services.AddScoped<IDocumentFileReader>(sp => sp.GetRequiredService<LocalStorageService>());

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(Application.Commands.CreateKnowledgeBaseCommandHandler).Assembly));

        return services;
    }
}
