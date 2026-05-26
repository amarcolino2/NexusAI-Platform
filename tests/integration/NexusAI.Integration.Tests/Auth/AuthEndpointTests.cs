using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using NexusAI.Integration.Tests.Infrastructure;
using NexusAI.Modules.Identity.Contracts.Commands;
using NexusAI.Modules.Identity.Contracts.DTOs;

namespace NexusAI.Integration.Tests.Auth;

public sealed class AuthEndpointTests : IClassFixture<IntegrationTestFixture>
{
    private readonly HttpClient _client;

    public AuthEndpointTests(IntegrationTestFixture fixture)
    {
        _client = fixture.CreateClient();
    }

    [Fact]
    public async Task Register_WithValidData_ShouldReturn201WithTokens()
    {
        var command = new RegisterUserCommand(
            Email: $"test-{Guid.NewGuid()}@example.com",
            Password: "StrongPass123!",
            DisplayName: "Test User",
            WorkspaceName: "Test Workspace");

        var response = await _client.PostAsJsonAsync("/api/v1/auth/register", command);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var body = await response.Content.ReadFromJsonAsync<AuthTokenDto>();
        body.Should().NotBeNull();
        body!.AccessToken.Should().NotBeNullOrEmpty();
        body.RefreshToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Login_WithInvalidCredentials_ShouldReturn401()
    {
        var command = new LoginUserCommand(
            Email: "nonexistent@example.com",
            Password: "wrong-password");

        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", command);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_WithoutToken_ShouldReturn401()
    {
        var response = await _client.GetAsync("/api/v1/auth/me");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
