namespace SportCourt.Web.Models;

// Historical storage only: chat was removed. Keep these mappings and applied migrations
// so database upgrades do not silently drop existing conversation data.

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
