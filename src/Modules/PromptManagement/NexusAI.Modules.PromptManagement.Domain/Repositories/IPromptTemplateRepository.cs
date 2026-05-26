using NexusAI.Modules.PromptManagement.Domain.Aggregates;

namespace NexusAI.Modules.PromptManagement.Domain.Repositories;

public interface IPromptTemplateRepository
{
    Task<PromptTemplate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PromptTemplate>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default);
    Task AddAsync(PromptTemplate template, CancellationToken cancellationToken = default);
    Task UpdateAsync(PromptTemplate template, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
