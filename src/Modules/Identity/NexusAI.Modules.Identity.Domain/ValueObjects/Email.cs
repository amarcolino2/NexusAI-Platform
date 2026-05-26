using NexusAI.SharedKernel.Domain;

namespace NexusAI.Modules.Identity.Domain.ValueObjects;

public sealed class Email : ValueObject
{
    public string Value { get; }

    private Email(string value) => Value = value;

    public static Email Create(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainException("INVALID_EMAIL", "Email cannot be empty.");

        email = email.Trim().ToLowerInvariant();

        if (!email.Contains('@') || email.Length > 254)
            throw new DomainException("INVALID_EMAIL", $"'{email}' is not a valid email address.");

        return new Email(email);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}
