using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusAI.Modules.Identity.Application.Services;
using NexusAI.Modules.Identity.Domain.Repositories;
using NexusAI.Modules.Identity.Infrastructure.Persistence;
using NexusAI.Modules.Identity.Infrastructure.Repositories;
using NexusAI.Modules.Identity.Infrastructure.Services;

namespace NexusAI.Modules.Identity.Infrastructure;

public static class IdentityModuleExtensions
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Persistence
        services.AddSingleton<IdentityDbContext>();

        // Repositories
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IWorkspaceRepository, WorkspaceRepository>();

        // Services
        services.AddScoped<IPasswordHasher, BcryptPasswordHasher>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        // MediatR handlers from Application layer
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(Application.Commands.RegisterUserCommandHandler).Assembly));

        return services;
    }
}
