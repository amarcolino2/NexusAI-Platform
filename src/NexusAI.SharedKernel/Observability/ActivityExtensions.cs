using System.Diagnostics;

namespace NexusAI.SharedKernel.Observability;

/// <summary>
/// Fluent extension methods for enriching <see cref="Activity"/> spans with
/// NexusAI-specific semantic conventions.
/// </summary>
public static class ActivityExtensions
{
    // ── Generic helpers ─────────────────────────────────────────────────────
    public static Activity? SetTag(this Activity? activity, string key, object? value)
    {
        activity?.SetTag(key, value?.ToString());
        return activity;
    }

    public static Activity? RecordException(this Activity? activity, Exception exception)
    {
        activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
        activity?.RecordException(exception);
        return activity;
    }

    // ── Identity ────────────────────────────────────────────────────────────
    public static Activity? SetUserId(this Activity? activity, string userId)
        => activity?.SetTag("enduser.id", userId);

    public static Activity? SetWorkspaceId(this Activity? activity, string workspaceId)
        => activity?.SetTag("nexusai.workspace.id", workspaceId);

    public static Activity? SetCorrelationId(this Activity? activity, string correlationId)
        => activity?.SetTag("nexusai.correlation_id", correlationId);

    // ── LLM / AI ────────────────────────────────────────────────────────────
    public static Activity? SetLlmProvider(this Activity? activity, string provider)
        => activity?.SetTag("gen_ai.system", provider);

    public static Activity? SetLlmModel(this Activity? activity, string model)
        => activity?.SetTag("gen_ai.request.model", model);

    public static Activity? SetTokensUsed(this Activity? activity, int promptTokens, int completionTokens)
    {
        activity?.SetTag("gen_ai.usage.prompt_tokens", promptTokens.ToString());
        activity?.SetTag("gen_ai.usage.completion_tokens", completionTokens.ToString());
        activity?.SetTag("gen_ai.usage.total_tokens", (promptTokens + completionTokens).ToString());
        return activity;
    }

    public static Activity? SetFromCache(this Activity? activity, bool fromCache)
        => activity?.SetTag("nexusai.cache.hit", fromCache.ToString().ToLower());

    public static Activity? SetRagSources(this Activity? activity, int sourceCount)
        => activity?.SetTag("nexusai.rag.source_count", sourceCount.ToString());

    // ── Documents ───────────────────────────────────────────────────────────
    public static Activity? SetDocumentId(this Activity? activity, Guid documentId)
        => activity?.SetTag("nexusai.document.id", documentId.ToString());

    public static Activity? SetKnowledgeBaseId(this Activity? activity, Guid kbId)
        => activity?.SetTag("nexusai.knowledge_base.id", kbId.ToString());

    public static Activity? SetChunkCount(this Activity? activity, int count)
        => activity?.SetTag("nexusai.document.chunk_count", count.ToString());

    // ── CQRS ────────────────────────────────────────────────────────────────
    public static Activity? SetCommandName(this Activity? activity, string commandName)
        => activity?.SetTag("nexusai.cqrs.type", commandName);

    public static Activity? SetSuccess(this Activity? activity, bool success)
    {
        activity?.SetTag("nexusai.success", success.ToString().ToLower());
        if (!success) activity?.SetStatus(ActivityStatusCode.Error);
        return activity;
    }
}
