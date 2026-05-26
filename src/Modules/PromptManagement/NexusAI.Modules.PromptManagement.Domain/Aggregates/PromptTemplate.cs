using NexusAI.SharedKernel.Domain;

namespace NexusAI.Modules.PromptManagement.Domain.Aggregates;

public sealed class PromptTemplate : AggregateRoot
{
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Template { get; private set; } = string.Empty;
    public IReadOnlyList<string> Variables { get; private set; } = Array.Empty<string>();
    public Guid WorkspaceId { get; private set; }
    public int Version { get; private set; } = 1;
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private PromptTemplate() { }

    public static PromptTemplate Create(
        string name, string description, string template,
        IReadOnlyList<string> variables, Guid workspaceId)
    {
        return new PromptTemplate
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Description = description.Trim(),
            Template = template,
            Variables = variables,
            WorkspaceId = workspaceId,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void Update(string name, string description, string template, IReadOnlyList<string> variables)
    {
        Name = name.Trim();
        Description = description.Trim();
        Template = template;
        Variables = variables;
        Version++;
        UpdatedAt = DateTime.UtcNow;
    }

    public string Render(IDictionary<string, string> parameters)
    {
        var result = Template;
        foreach (var (key, value) in parameters)
            result = result.Replace($"{{{{{key}}}}}", value);
        return result;
    }
}
