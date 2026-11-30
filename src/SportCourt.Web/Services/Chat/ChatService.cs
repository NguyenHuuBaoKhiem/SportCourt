using System.Data;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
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

    public async Task<ChatSessionState> SessionAsync(Guid id, CancellationToken ct)
    {
        var row = await db.ChatConversations.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        var unread = row is null ? 0 : await db.ChatMessages.CountAsync(m => m.ConversationId == id &&
            m.StaffUserId != null && m.Id > row.GuestReadMessageId, ct);
        return new(id, unread, row?.GuestName, row?.GuestPhone, row?.ResolvedAt is not null);
    }

    public static (string Name, string Phone) ValidateContact(string? name, string? phone)
    {
        if (name is null || name.Length > 160 || name.Any(char.IsControl))
            throw new HubException("Họ tên cần từ 2 đến 120 ký tự, không chứa số hoặc ký tự đặc biệt.");
        var normalizedName = Regex.Replace(name.Trim().Normalize(NormalizationForm.FormC), @"\s+", " ");
        if (!BookingService.IsValidCustomerName(normalizedName))
            throw new HubException("Họ tên cần từ 2 đến 120 ký tự, không chứa số hoặc ký tự đặc biệt.");
        var raw = phone?.Trim() ?? "";
        if (raw.Length > 32 || !Regex.IsMatch(raw, @"^\+?[0-9 ().-]+$"))
            throw new HubException("Vui lòng nhập số điện thoại Việt Nam hợp lệ.");
        var normalizedPhone = BookingService.NormalizePhone(raw);
        if (normalizedPhone.StartsWith("84", StringComparison.Ordinal)) normalizedPhone = "0" + normalizedPhone[2..];
        if (!BookingService.IsValidVietnamPhone(normalizedPhone))
            throw new HubException("Vui lòng nhập số điện thoại Việt Nam hợp lệ.");
        return (normalizedName, normalizedPhone);
    }

    public async Task<ChatSessionState> SaveContactAsync(Guid id, ChatContactInput input, CancellationToken ct)
    {
        var (name, phone) = ValidateContact(input.Name, input.Phone);
        if (!limiter.Allow($"profile:{id}")) throw new HubException("Bạn cập nhật quá nhanh. Vui lòng thử lại sau vài giây.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var conversation = await LockedConversationAsync(id, ct);
        if (conversation is null)
        {
            conversation = new ChatConversation { Id = id, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
            db.ChatConversations.Add(conversation);
        }
        conversation.GuestName = name;
        conversation.GuestPhone = phone;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await NotifyChangedAsync(id);
        return await SessionAsync(id, ct);
    }

    public async Task<ChatInbox> InboxAsync(int offset, string? search, string? state, CancellationToken ct)
    {
        offset = Math.Max(0, offset);
        var term = search?.Trim() ?? "";
        if (term.Length > 120) throw new HubException("Từ khóa tìm kiếm tối đa 120 ký tự.");
        if (state is not (null or "" or "all" or "waiting" or "unread" or "resolved"))
            throw new HubException("Bộ lọc hội thoại không hợp lệ.");
        var query = db.ChatConversations.AsNoTracking().Where(c => db.ChatMessages.Any(m => m.ConversationId == c.Id));
        var phoneTerm = term;
        if (Regex.IsMatch(term, @"^\+?[0-9 ().-]+$"))
        {
            var digits = BookingService.NormalizePhone(term);
            if (digits.StartsWith("84", StringComparison.Ordinal)) digits = "0" + digits[2..];
            if (digits.Length > 0) phoneTerm = digits;
        }
        if (term.Length > 0) query = query.Where(c => (c.GuestName != null && c.GuestName.Contains(term)) ||
            (c.GuestPhone != null && c.GuestPhone.Contains(phoneTerm)));
        if (state == "resolved") query = query.Where(c => c.ResolvedAt != null);
        if (state == "waiting") query = query.Where(c => c.ResolvedAt == null &&
            db.ChatMessages.Where(m => m.ConversationId == c.Id).OrderByDescending(m => m.Id)
                .Select(m => m.StaffUserId == null).FirstOrDefault());
        if (state == "unread") query = query.Where(c => db.ChatMessages.Any(m => m.ConversationId == c.Id &&
            m.StaffUserId == null && m.Id > c.StaffReadMessageId));
        var rows = await query.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id).Skip(offset).Take(PageSize + 1)
            .Select(c => new
            {
                c.Id, c.GuestName, c.GuestPhone, c.UpdatedAt, c.ResolvedAt,
                Preview = db.ChatMessages.Where(m => m.ConversationId == c.Id).OrderByDescending(m => m.Id)
                    .Select(m => m.Content).FirstOrDefault() ?? "",
                LastFromGuest = db.ChatMessages.Where(m => m.ConversationId == c.Id).OrderByDescending(m => m.Id)
                    .Select(m => m.StaffUserId == null).FirstOrDefault(),
                UnreadCount = db.ChatMessages.Count(m => m.ConversationId == c.Id &&
                    m.StaffUserId == null && m.Id > c.StaffReadMessageId)
            }).ToListAsync(ct);
        var unread = await db.ChatMessages.CountAsync(m => m.StaffUserId == null &&
            db.ChatConversations.Any(c => c.Id == m.ConversationId && m.Id > c.StaffReadMessageId), ct);
        return new ChatInbox(rows.Take(PageSize).Select(row => new ChatConversationDto(row.Id,
            row.GuestName ?? "Khách " + row.Id.ToString("N")[..6].ToUpperInvariant(), row.GuestPhone,
            row.Preview, row.UpdatedAt, row.UnreadCount,
            row.ResolvedAt is not null ? "resolved" : row.LastFromGuest ? "waiting" : "replied")).ToList(), unread, rows.Count > PageSize);
    }

    public async Task<ChatConversationDto?> DetailsAsync(Guid id, CancellationToken ct)
    {
        var row = await db.ChatConversations.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        if (row is null) return null;
        var last = await db.ChatMessages.AsNoTracking().Where(m => m.ConversationId == id).OrderByDescending(m => m.Id).FirstOrDefaultAsync(ct);
        var unread = await db.ChatMessages.CountAsync(m => m.ConversationId == id && m.StaffUserId == null && m.Id > row.StaffReadMessageId, ct);
        return new(id, row.GuestName ?? "Khách " + id.ToString("N")[..6].ToUpperInvariant(), row.GuestPhone,
            last?.Content ?? "", row.UpdatedAt, unread, row.ResolvedAt is not null ? "resolved" : last?.StaffUserId is null ? "waiting" : "replied");
    }

    private Task<ChatConversation?> LockedConversationAsync(Guid id, CancellationToken ct) => db.ChatConversations
        .FromSqlInterpolated($"SELECT * FROM [dbo].[ChatConversations] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}")
        .SingleOrDefaultAsync(ct);

    public async Task SetResolvedAsync(Guid id, bool resolved, StaffUser staff, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var conversation = await LockedConversationAsync(id, ct) ?? throw new HubException("Không tìm thấy cuộc trò chuyện.");
        conversation.ResolvedAt = resolved ? DateTimeOffset.UtcNow : null;
        conversation.ResolvedByStaffUserId = resolved ? staff.Id : null;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await NotifyChangedAsync(id);
    }

    private async Task NotifyChangedAsync(Guid id)
    {
        try
        {
            await hub.Clients.Group(SupportChatHub.ConversationGroup(id)).SendAsync("ConversationChanged", id);
            await hub.Clients.Group(SupportChatHub.StaffGroup).SendAsync("InboxChanged", id);
        }
        catch (Exception error) { logger.LogWarning(error, "Chat state saved but notification failed for {ConversationId}", id); }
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
        var conversation = await LockedConversationAsync(conversationId, ct)
            ?? throw new HubException("Vui lòng nhập họ tên và số điện thoại trước khi chat.");
        if (staff is null && (conversation.GuestName is null || conversation.GuestPhone is null))
            throw new HubException("Vui lòng nhập họ tên và số điện thoại trước khi chat.");
        var previous = await db.ChatMessages.AsNoTracking()
            .SingleOrDefaultAsync(message => message.ConversationId == conversationId && message.ClientMessageId == clientMessageId, ct);
        if (previous is not null)
        {
            if (previous.StaffUserId != staff?.Id || previous.Content != text)
                throw new HubException("Mã gửi tin đã được sử dụng. Vui lòng gửi lại.");
            return ToDto(previous);
        }
        if (staff is not null && conversation.ResolvedAt is not null)
            throw new HubException("Hội thoại đã được xử lý. Hãy mở lại trước khi trả lời.");
        if (!limiter.Allow(staff is null ? $"guest:{conversationId}" : $"staff:{staff.Id}"))
            throw new HubException("Bạn gửi quá nhanh. Vui lòng đợi vài giây rồi thử lại.");
        var message = new ChatMessage
        {
            ConversationId = conversationId, ClientMessageId = clientMessageId,
            StaffUserId = staff?.Id, SenderName = staff?.DisplayName ?? conversation.GuestName ?? "Khách",
            Content = text, SentAt = DateTimeOffset.UtcNow
        };
        db.ChatMessages.Add(message);
        conversation.UpdatedAt = message.SentAt;
        // A new customer question reopens the same conversation; previous messages remain unchanged.
        if (staff is null) { conversation.ResolvedAt = null; conversation.ResolvedByStaffUserId = null; }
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
        int changed;
        if (staff)
            changed = await query.Where(c => c.StaffReadMessageId < readTo)
                .ExecuteUpdateAsync(set => set.SetProperty(c => c.StaffReadMessageId, readTo), ct);
        else
            changed = await query.Where(c => c.GuestReadMessageId < readTo)
                .ExecuteUpdateAsync(set => set.SetProperty(c => c.GuestReadMessageId, readTo), ct);
        if (changed == 0) return;
        try
        {
            if (staff) await hub.Clients.Group(SupportChatHub.StaffGroup).SendAsync("InboxChanged", conversationId, ct);
            else await hub.Clients.Group(SupportChatHub.ConversationGroup(conversationId)).SendAsync("GuestReadChanged", conversationId, ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested) { logger.LogDebug(error, "Could not broadcast chat read state"); }
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => db.ChatConversations.AnyAsync(conversation => conversation.Id == id, ct);

    private static ChatMessageDto ToDto(ChatMessage message) => new(message.Id, message.ConversationId,
        message.ClientMessageId, message.StaffUserId.HasValue, message.SenderName, message.Content, message.SentAt);
}
