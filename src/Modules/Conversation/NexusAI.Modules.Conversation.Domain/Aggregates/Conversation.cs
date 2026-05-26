using NexusAI.SharedKernel.Domain;

namespace NexusAI.Modules.Conversation.Domain.Aggregates;

public enum MessageRole { User, Assistant, System }

public sealed class Conversation : AggregateRoot
{
    private readonly List<Message> _messages = new();

    public string Title { get; private set; } = string.Empty;
    public Guid KnowledgeBaseId { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; }
    public DateTime? LastMessageAt { get; private set; }
    public IReadOnlyList<Message> Messages => _messages.AsReadOnly();

    private Conversation() { }

    public static Conversation Create(string title, Guid knowledgeBaseId, string userId)
    {
        return new Conversation
        {
            Id = Guid.NewGuid(),
            Title = title.Trim(),
            KnowledgeBaseId = knowledgeBaseId,
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        };
    }

    public Message AddMessage(string content, MessageRole role, int? promptTokens = null, int? completionTokens = null)
    {
        var msg = Message.Create(Id, content, role, promptTokens, completionTokens);
        _messages.Add(msg);
        LastMessageAt = DateTime.UtcNow;
        return msg;
    }

    public void Delete() => IsActive = false;
}

public sealed class Message : Entity
{
    public Guid ConversationId { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public MessageRole Role { get; private set; }
    public int? PromptTokens { get; private set; }
    public int? CompletionTokens { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private Message() { }

    public static Message Create(
        Guid conversationId, string content,
        MessageRole role, int? promptTokens, int? completionTokens)
    {
        return new Message
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            Content = content,
            Role = role,
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
            CreatedAt = DateTime.UtcNow
        };
    }
}
