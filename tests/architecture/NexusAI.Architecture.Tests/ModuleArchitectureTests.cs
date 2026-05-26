using NetArchTest.Rules;
using FluentAssertions;

namespace NexusAI.Architecture.Tests;

public sealed class ModuleArchitectureTests
{
    // ── Domain Isolation ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("NexusAI.Modules.Identity.Domain")]
    [InlineData("NexusAI.Modules.KnowledgeBase.Domain")]
    [InlineData("NexusAI.Modules.Embeddings.Domain")]
    [InlineData("NexusAI.Modules.Conversation.Domain")]
    [InlineData("NexusAI.Modules.AIOrchestration.Domain")]
    [InlineData("NexusAI.Modules.PromptManagement.Domain")]
    [InlineData("NexusAI.Modules.Observability.Domain")]
    public void Domain_ShouldNot_DependOnApplication(string domainAssemblyName)
    {
        var assembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == domainAssemblyName);

        if (assembly is null) return; // Assembly not loaded in this test run

        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny("MediatR", "FluentValidation")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"{domainAssemblyName} domain must not depend on application-layer frameworks: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
    }

    [Theory]
    [InlineData("NexusAI.Modules.Identity.Domain")]
    [InlineData("NexusAI.Modules.KnowledgeBase.Domain")]
    [InlineData("NexusAI.Modules.Embeddings.Domain")]
    [InlineData("NexusAI.Modules.Conversation.Domain")]
    [InlineData("NexusAI.Modules.AIOrchestration.Domain")]
    [InlineData("NexusAI.Modules.PromptManagement.Domain")]
    public void Domain_ShouldNot_DependOnInfrastructure(string domainAssemblyName)
    {
        var assembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == domainAssemblyName);

        if (assembly is null) return;

        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny("MongoDB.Driver", "StackExchange.Redis", "OpenAI")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"{domainAssemblyName} domain must not depend on infrastructure: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
    }

    // ── Application Layer Isolation ───────────────────────────────────────────

    [Theory]
    [InlineData("NexusAI.Modules.Identity.Application")]
    [InlineData("NexusAI.Modules.KnowledgeBase.Application")]
    [InlineData("NexusAI.Modules.Embeddings.Application")]
    [InlineData("NexusAI.Modules.Conversation.Application")]
    [InlineData("NexusAI.Modules.AIOrchestration.Application")]
    [InlineData("NexusAI.Modules.PromptManagement.Application")]
    public void Application_ShouldNot_DependOnInfrastructure(string assemblyName)
    {
        var assembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == assemblyName);

        if (assembly is null) return;

        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny("MongoDB.Driver", "StackExchange.Redis")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"{assemblyName} application must not depend on infrastructure: {string.Join(", ", result.FailingTypeNames ?? Array.Empty<string>())}");
    }

    // ── Cross-Module Contract Rule ─────────────────────────────────────────────

    [Fact]
    public void Modules_ShouldOnly_CrossReference_ViaContracts()
    {
        var modules = new[] { "Identity", "KnowledgeBase", "Embeddings", "Conversation", "AIOrchestration", "PromptManagement", "Observability" };

        foreach (var module in modules)
        {
            var domainAssembly = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == $"NexusAI.Modules.{module}.Domain");

            if (domainAssembly is null) continue;

            // Domain assemblies must not reference other modules' Domain/Application/Infrastructure
            var forbiddenDeps = modules
                .Where(m => m != module)
                .SelectMany(m => new[]
                {
                    $"NexusAI.Modules.{m}.Domain",
                    $"NexusAI.Modules.{m}.Application",
                    $"NexusAI.Modules.{m}.Infrastructure"
                })
                .ToArray();

            var result = Types.InAssembly(domainAssembly)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenDeps)
                .GetResult();

            result.IsSuccessful.Should().BeTrue(
                $"{module}.Domain must only cross-reference other modules via Contracts");
        }
    }
}
