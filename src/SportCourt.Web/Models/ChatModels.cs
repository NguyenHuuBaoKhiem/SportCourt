namespace SportCourt.Web.Models;

public sealed class ChatConversation
{
    public Guid Id { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public string? GuestName { get; set; }
    public string? GuestPhone { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public int? ResolvedByStaffUserId { get; set; }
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
public sealed record ChatConversationDto(Guid Id, string Name, string? Phone, string Preview,
    DateTimeOffset UpdatedAt, int UnreadCount, string Status);

public sealed record ChatSessionState(Guid ConversationId, int UnreadCount, string? Name, string? Phone, bool IsResolved);
public sealed record ChatContactInput(string? Name, string? Phone);

public sealed record ChatInbox(IReadOnlyList<ChatConversationDto> Conversations, int UnreadCount, bool HasMore);
