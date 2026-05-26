using FluentAssertions;
using NexusAI.Modules.Identity.Domain.Aggregates;
using NexusAI.Modules.Identity.Domain.Events;
using NexusAI.Modules.Identity.Domain.ValueObjects;

namespace NexusAI.Modules.Identity.Domain.Tests;

public class UserTests
{
    [Fact]
    public void Create_WithValidData_ReturnsUserWithDomainEvent()
    {
        // Arrange
        var email = Email.Create("alice@example.com");
        var password = HashedPassword.Create("$2a$12$hashedpasswordvalue");
        var workspaceId = Guid.NewGuid();

        // Act
        var user = User.Create(email, password, "Alice", workspaceId);

        // Assert
        user.Email.Should().Be(email);
        user.DisplayName.Should().Be("Alice");
        user.WorkspaceId.Should().Be(workspaceId);
        user.IsActive.Should().BeTrue();

        var events = user.DomainEvents;
        events.Should().HaveCount(1);
        events.Single().Should().BeOfType<UserRegisteredEvent>();
    }

    [Fact]
    public void SetRefreshToken_StoresTokenAndExpiry()
    {
        var user = CreateTestUser();
        var tokenHash = "hashed_refresh_token_value";
        var expiry = DateTime.UtcNow.AddDays(7);

        user.SetRefreshToken(tokenHash, expiry);

        user.RefreshTokenHash.Should().Be(tokenHash);
        user.RefreshTokenExpiresAt.Should().BeCloseTo(expiry, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void IsRefreshTokenValid_WithValidToken_ReturnsTrue()
    {
        var user = CreateTestUser();
        var token = "valid_token";
        user.SetRefreshToken(token, DateTime.UtcNow.AddDays(7));

        user.IsRefreshTokenValid(token).Should().BeTrue();
    }

    [Fact]
    public void IsRefreshTokenValid_WithExpiredToken_ReturnsFalse()
    {
        var user = CreateTestUser();
        user.SetRefreshToken("expired", DateTime.UtcNow.AddSeconds(-1));

        user.IsRefreshTokenValid("expired").Should().BeFalse();
    }

    [Fact]
    public void IsRefreshTokenValid_WithWrongToken_ReturnsFalse()
    {
        var user = CreateTestUser();
        user.SetRefreshToken("correct_token", DateTime.UtcNow.AddDays(7));

        user.IsRefreshTokenValid("wrong_token").Should().BeFalse();
    }

    [Fact]
    public void RevokeRefreshToken_ClearsToken()
    {
        var user = CreateTestUser();
        user.SetRefreshToken("some_token", DateTime.UtcNow.AddDays(7));

        user.RevokeRefreshToken();

        user.IsRefreshTokenValid("some_token").Should().BeFalse();
    }

    private static User CreateTestUser() =>
        User.Create(
            Email.Create("test@example.com"),
            HashedPassword.Create("$2a$12$hashedpassword"),
            "Test User",
            Guid.NewGuid());
}
