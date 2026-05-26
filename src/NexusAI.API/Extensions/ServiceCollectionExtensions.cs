using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using NexusAI.SharedKernel.Observability;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using StackExchange.Redis;

namespace NexusAI.API.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddNexusSwagger(this IServiceCollection services)
    {
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "NexusAI Platform API",
                Version = "v1",
                Description = "AI-powered knowledge management and conversational AI platform"
            });

            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter your JWT token"
            });

            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                    },
                    Array.Empty<string>()
                }
            });
        });

        return services;
    }

    public static IServiceCollection AddNexusAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidAudience = configuration["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(configuration["Jwt:Secret"]
                            ?? throw new InvalidOperationException("JWT secret not configured")))
                };
            });

        return services;
    }

    public static IServiceCollection AddNexusAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy("RequireAdmin", policy => policy.RequireRole("Admin"));
            options.AddPolicy("RequireUser", policy => policy.RequireAuthenticatedUser());
        });

        return services;
    }

    public static IServiceCollection AddNexusRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.User?.FindFirst("sub")?.Value
                        ?? httpContext.Connection.RemoteIpAddress?.ToString()
                        ?? "unknown",
                    factory: partition => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1)
                    }));

            options.OnRejected = async (context, token) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsync("Rate limit exceeded.", token);
            };
        });

        return services;
    }

    public static IServiceCollection AddNexusHealthChecks(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var nexusStreamUrl = configuration["NexusStream:BaseUrl"] ?? "http://localhost:8081";

        services
            .AddHealthChecks()
            .AddMongoDb(
                mongodbConnectionString: configuration.GetConnectionString("MongoDB")
                    ?? "mongodb://localhost:27017",
                name: "mongodb",
                tags: new[] { "ready", "db" })
            .AddRedis(
                redisConnectionString: configuration.GetConnectionString("Redis") ?? "localhost:6379",
                name: "redis",
                tags: new[] { "ready", "cache" })
            .AddUrlGroup(
                uri: new Uri(nexusStreamUrl + "/healthz"),
                name: "nexus-stream",
                tags: new[] { "ready", "downstream" });

        return services;
    }

    public static IServiceCollection AddNexusOpenTelemetry(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var serviceName    = configuration["OpenTelemetry:ServiceName"]    ?? "nexusai-api";
        var serviceVersion = configuration["OpenTelemetry:ServiceVersion"] ?? "1.0.0";
        var otlpEndpoint   = configuration["OpenTelemetry:OtlpEndpoint"]   ?? "http://localhost:4317";
        var environment    = configuration["ASPNETCORE_ENVIRONMENT"]       ?? "Production";

        // Expose a named IConnectionMultiplexer to the Redis OTel instrumentation
        services.AddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                configuration.GetConnectionString("Redis") ?? "localhost:6379"));

        services
            .AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName:        serviceName,
                    serviceVersion:     serviceVersion,
                    serviceInstanceId:  Environment.MachineName)
                .AddAttributes(new Dictionary<string, object>
                {
                    ["deployment.environment"] = environment,
                    ["host.name"]              = Environment.MachineName,
                    ["process.runtime.name"]   = "dotnet"
                })
                .AddTelemetrySdk()
                .AddEnvironmentVariableDetector())
            .WithTracing(tracing => tracing
                .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(1.0)))  // collector does tail-sampling
                .AddAspNetCoreInstrumentation(opts =>
                {
                    opts.RecordException = true;
                    opts.Filter = ctx =>
                        !ctx.Request.Path.StartsWithSegments("/metrics") &&
                        !ctx.Request.Path.StartsWithSegments("/health");
                })
                .AddHttpClientInstrumentation(opts => opts.RecordException = true)
                .AddRedisInstrumentation()                                               // StackExchange.Redis spans
                .AddSource("MongoDB.Driver.Core.Extensions.DiagnosticSources")          // MongoDB spans
                .AddSource("NexusAI.*")                                                  // all platform activity sources
                .AddOtlpExporter(o =>
                {
                    o.Endpoint = new Uri(otlpEndpoint);
                    o.Protocol = OtlpExportProtocol.Grpc;
                }))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(NexusAIMetrics.MeterName)
                .AddPrometheusExporter()
                .AddOtlpExporter(o =>
                {
                    o.Endpoint = new Uri(otlpEndpoint);
                    o.Protocol = OtlpExportProtocol.Grpc;
                }));

        // Bridge Serilog log events into the OTel LogRecord pipeline so they appear in Jaeger / OTLP
        services.AddLogging(logging =>
            logging.AddOpenTelemetry(opts =>
            {
                opts.IncludeScopes            = true;
                opts.IncludeFormattedMessage  = true;
                opts.ParseStateValues         = true;
                opts.AddOtlpExporter(o =>
                {
                    o.Endpoint = new Uri(otlpEndpoint);
                    o.Protocol = OtlpExportProtocol.Grpc;
                });
            }));

        return services;
    }

    public static IServiceCollection AddNexusCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? new[] { "http://localhost:3000" };

        services.AddCors(options =>
        {
            options.AddPolicy("NexusAI", policy =>
                policy.WithOrigins(allowedOrigins)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials());
        });

        return services;
    }
}
