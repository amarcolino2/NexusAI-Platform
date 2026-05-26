using NexusAI.SharedKernel.Domain;

namespace NexusAI.Modules.Identity.Domain.ValueObjects;

public sealed class HashedPassword : ValueObject
{
    public string Hash { get; }

    private HashedPassword(string hash) => Hash = hash;

    public static HashedPassword FromHash(string hash)
    {
        if (string.IsNullOrWhiteSpace(hash))
            throw new DomainException("INVALID_PASSWORD_HASH", "Password hash cannot be empty.");

        return new HashedPassword(hash);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Hash;
    }
}
