using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusAI.Modules.Conversation.Domain.Repositories;
using NexusAI.Modules.Conversation.Infrastructure.Repositories;

namespace NexusAI.Modules.Conversation.Infrastructure;

public static class ConversationModuleExtensions
{
    public static IServiceCollection AddConversationModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<Persistence.ConversationDbContext>();
        services.AddScoped<IConversationRepository, ConversationRepository>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(Application.Commands.CreateConversationCommandHandler).Assembly));

        return services;
    }
}
