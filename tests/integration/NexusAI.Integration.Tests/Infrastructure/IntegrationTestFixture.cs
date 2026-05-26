using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.MongoDb;
using Testcontainers.Redis;

namespace NexusAI.Integration.Tests.Infrastructure;

public sealed class IntegrationTestFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MongoDbContainer _mongo = new MongoDbBuilder()
        .WithImage("mongo:7.0")
        .WithPortBinding(27017, true)
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder()
        .WithImage("redis:7.2-alpine")
        .WithPortBinding(6379, true)
        .Build();

    public async Task InitializeAsync()
    {
        await _mongo.StartAsync();
        await _redis.StartAsync();
    }

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Override connection strings with test containers
            services.Configure<Microsoft.Extensions.Configuration.IConfiguration>(cfg => { });
        });

        builder.UseSetting("ConnectionStrings:MongoDB", _mongo.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Jwt:Secret", "nexusai-integration-test-secret-key-256bits!");
        builder.UseSetting("OpenAI:ApiKey", "test-key-not-real");
        builder.UseSetting("ASPNETCORE_ENVIRONMENT", "Development");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _mongo.DisposeAsync();
        await _redis.DisposeAsync();
    }
}
