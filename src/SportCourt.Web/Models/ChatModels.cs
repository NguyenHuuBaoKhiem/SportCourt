namespace SportCourt.Web.Models;

public sealed class ChatConversation
{
    public Guid Id { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int StaffReadMessageId { get; set; }
    public int GuestReadMessageId { get; set; }
}

public sealed class ChatMessage
{
    public int Id { get; set; }
    public Guid ConversationId { get; set; }
    public Guid ClientMessageId { get; set; }
    public int? StaffUserId { get; set; }
    public string SenderName { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTimeOffset SentAt { get; set; }
}

public sealed record ChatMessageDto(int Id, Guid ConversationId, Guid ClientMessageId,
    bool FromStaff, string SenderName, string Content, DateTimeOffset SentAt);

public sealed record ChatHistory(IReadOnlyList<ChatMessageDto> Messages, bool HasOlder);
public sealed record ChatConversationDto(Guid Id, string Name, string Preview,
    DateTimeOffset UpdatedAt, int UnreadCount);

public sealed record ChatInbox(IReadOnlyList<ChatConversationDto> Conversations, int UnreadCount, bool HasMore);
