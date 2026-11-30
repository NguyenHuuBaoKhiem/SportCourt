using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Hubs;
using SportCourt.Web.Models;

namespace SportCourt.Web.Services.Chat;

public sealed class ChatService(SportCourtDbContext db, IHubContext<SupportChatHub> hub,
    ChatSendLimiter limiter, ILogger<ChatService> logger)
{
    public const int MaxMessageLength = 1000;
    public const int PageSize = 50;

    public async Task<StaffUser> RequireStaffAsync(ClaimsPrincipal? principal, CancellationToken ct)
    {
        if (principal?.Identity?.IsAuthenticated == true &&
            int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            var staff = await db.StaffUsers.AsNoTracking()
                .SingleOrDefaultAsync(user => user.Id == id && user.IsActive, ct);
            if (staff is not null) return staff;
        }
        throw new HubException("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập nhân viên.");
    }

    public async Task<ChatHistory> HistoryAsync(Guid id, int? beforeId, CancellationToken ct)
    {
        var query = db.ChatMessages.AsNoTracking().Where(message => message.ConversationId == id);
        if (beforeId.HasValue) query = query.Where(message => message.Id < beforeId.Value);
        var rows = await query.OrderByDescending(message => message.Id).Take(PageSize + 1)
            .Select(message => new ChatMessageDto(message.Id, message.ConversationId, message.ClientMessageId,
                message.StaffUserId != null, message.SenderName, message.Content, message.SentAt)).ToListAsync(ct);
        return new ChatHistory(rows.Take(PageSize).Reverse().ToList(), rows.Count > PageSize);
    }

    public async Task<ChatInbox> InboxAsync(int offset, CancellationToken ct)
    {
        offset = Math.Max(0, offset);
        var rows = await db.ChatConversations.AsNoTracking()
            .OrderByDescending(conversation => conversation.UpdatedAt).ThenBy(conversation => conversation.Id)
            .Skip(offset).Take(PageSize + 1)
            .Select(conversation => new
            {
                conversation.Id, conversation.UpdatedAt,
                Preview = db.ChatMessages.Where(message => message.ConversationId == conversation.Id)
                    .OrderByDescending(message => message.Id).Select(message => message.Content).FirstOrDefault() ?? "",
                UnreadCount = db.ChatMessages.Count(message => message.ConversationId == conversation.Id &&
                    message.StaffUserId == null && message.Id > conversation.StaffReadMessageId)
            }).ToListAsync(ct);
        var unread = await db.ChatMessages.CountAsync(message => message.StaffUserId == null &&
            db.ChatConversations.Any(conversation => conversation.Id == message.ConversationId &&
                message.Id > conversation.StaffReadMessageId), ct);
        return new ChatInbox(rows.Take(PageSize).Select(row =>
            new ChatConversationDto(row.Id, "Khách " + row.Id.ToString("N")[..6].ToUpperInvariant(),
                row.Preview, row.UpdatedAt, row.UnreadCount)).ToList(), unread, rows.Count > PageSize);
    }

    public static string ValidateContent(string? content)
    {
        var value = content?.Replace("\r\n", "\n").Trim() ?? "";
        if (value.Length is 0 or > MaxMessageLength ||
            value.Any(character => char.IsControl(character) && character is not ('\n' or '\t')))
            throw new HubException($"Tin nhắn cần từ 1 đến {MaxMessageLength} ký tự.");
        return value;
    }

    public async Task<ChatMessageDto> SendAsync(Guid conversationId, Guid clientMessageId,
        string? content, StaffUser? staff, CancellationToken ct)
    {
        var text = ValidateContent(content);
        if (conversationId == Guid.Empty || clientMessageId == Guid.Empty)
            throw new HubException("Thông tin hội thoại không hợp lệ.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // Serialize the first message and all sends within one conversation.
        var conversation = await db.ChatConversations
            .FromSqlInterpolated($"SELECT * FROM [dbo].[ChatConversations] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {conversationId}")
            .SingleOrDefaultAsync(ct);
        if (conversation is null)
        {
            if (staff is not null) throw new HubException("Không tìm thấy cuộc trò chuyện.");
            conversation = new ChatConversation { Id = conversationId, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
            db.ChatConversations.Add(conversation);
            await db.SaveChangesAsync(ct);
        }
        var previous = await db.ChatMessages.AsNoTracking()
            .SingleOrDefaultAsync(message => message.ConversationId == conversationId && message.ClientMessageId == clientMessageId, ct);
        if (previous is not null)
        {
            if (previous.StaffUserId != staff?.Id || previous.Content != text)
                throw new HubException("Mã gửi tin đã được sử dụng. Vui lòng gửi lại.");
            return ToDto(previous);
        }
        if (!limiter.Allow(staff is null ? $"guest:{conversationId}" : $"staff:{staff.Id}"))
            throw new HubException("Bạn gửi quá nhanh. Vui lòng đợi vài giây rồi thử lại.");
        var message = new ChatMessage
        {
            ConversationId = conversationId, ClientMessageId = clientMessageId,
            StaffUserId = staff?.Id, SenderName = staff?.DisplayName ?? "Khách",
            Content = text, SentAt = DateTimeOffset.UtcNow
        };
        db.ChatMessages.Add(message);
        conversation.UpdatedAt = message.SentAt;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        var dto = ToDto(message);
        try
        {
            await hub.Clients.Group(SupportChatHub.ConversationGroup(conversationId)).SendAsync("MessageReceived", dto, CancellationToken.None);
            await hub.Clients.Group(SupportChatHub.StaffGroup).SendAsync("InboxChanged", conversationId, CancellationToken.None);
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Chat message {MessageId} saved but could not be broadcast", message.Id);
        }
        return dto;
    }

    public async Task MarkReadAsync(Guid conversationId, int lastMessageId, bool staff, CancellationToken ct)
    {
        var latest = await db.ChatMessages.Where(message => message.ConversationId == conversationId)
            .MaxAsync(message => (int?)message.Id, ct) ?? 0;
        var readTo = Math.Clamp(lastMessageId, 0, latest);
        var query = db.ChatConversations.Where(conversation => conversation.Id == conversationId);
        if (staff)
            await query.Where(conversation => conversation.StaffReadMessageId < readTo)
                .ExecuteUpdateAsync(set => set.SetProperty(conversation => conversation.StaffReadMessageId, readTo), ct);
        else
            await query.Where(conversation => conversation.GuestReadMessageId < readTo)
                .ExecuteUpdateAsync(set => set.SetProperty(conversation => conversation.GuestReadMessageId, readTo), ct);
        if (staff)
        {
            try { await hub.Clients.Group(SupportChatHub.StaffGroup).SendAsync("InboxChanged", conversationId, ct); }
            catch (Exception error) when (!ct.IsCancellationRequested) { logger.LogDebug(error, "Could not broadcast chat read state"); }
        }
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => db.ChatConversations.AnyAsync(conversation => conversation.Id == id, ct);

    private static ChatMessageDto ToDto(ChatMessage message) => new(message.Id, message.ConversationId,
        message.ClientMessageId, message.StaffUserId.HasValue, message.SenderName, message.Content, message.SentAt);
}
