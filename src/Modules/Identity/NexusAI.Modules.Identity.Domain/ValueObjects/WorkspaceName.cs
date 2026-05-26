using NexusAI.SharedKernel.Domain;

namespace NexusAI.Modules.Identity.Domain.ValueObjects;

public sealed class WorkspaceName : ValueObject
{
    public const int MaxLength = 100;
    public const int MinLength = 2;

    public string Value { get; }

    private WorkspaceName(string value) => Value = value;

    public static WorkspaceName Create(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("INVALID_WORKSPACE_NAME", "Workspace name cannot be empty.");

        name = name.Trim();

        if (name.Length < MinLength || name.Length > MaxLength)
            throw new DomainException("INVALID_WORKSPACE_NAME",
                $"Workspace name must be between {MinLength} and {MaxLength} characters.");

        return new WorkspaceName(name);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}
