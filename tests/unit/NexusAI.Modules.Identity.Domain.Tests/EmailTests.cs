using FluentAssertions;
using NexusAI.Modules.Identity.Domain.ValueObjects;

namespace NexusAI.Modules.Identity.Domain.Tests;

public class EmailTests
{
    [Theory]
    [InlineData("user@example.com")]
    [InlineData("alice.bob+tag@domain.co.uk")]
    [InlineData("x@y.io")]
    public void Create_WithValidEmail_Succeeds(string address)
    {
        var act = () => Email.Create(address);
        act.Should().NotThrow();
        Email.Create(address).Value.Should().Be(address.ToLowerInvariant());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("missing@")]
    [InlineData("@domain.com")]
    public void Create_WithInvalidEmail_ThrowsDomainException(string address)
    {
        var act = () => Email.Create(address);
        act.Should().Throw<NexusAI.SharedKernel.Domain.DomainException>();
    }

    [Fact]
    public void Equality_SameCaseDifferentInput_IsEqual()
    {
        var e1 = Email.Create("User@Example.COM");
        var e2 = Email.Create("user@example.com");
        e1.Should().Be(e2);
    }
}
