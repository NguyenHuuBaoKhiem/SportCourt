using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SportCourt.Web.Models;
using SportCourt.Web.Services.Chat;

namespace SportCourt.Web.Hubs;

public sealed class SupportChatHub(ChatSession session, ChatService chat) : Hub
{
    public const string StaffGroup = "chat:staff";
    public static string ConversationGroup(Guid id) => $"chat:conversation:{id:N}";

    private Guid GuestId() => session.Read(Context.GetHttpContext())
        ?? throw new HubException("Phiên trò chuyện đã hết hạn. Vui lòng tải lại trang.");

    public Task WatchMine() => Groups.AddToGroupAsync(Context.ConnectionId, ConversationGroup(GuestId()), Context.ConnectionAborted);

    [Authorize]
    public async Task WatchInbox()
    {
        await chat.RequireStaffAsync(Context.User, Context.ConnectionAborted);
        await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup, Context.ConnectionAborted);
    }

    [Authorize]
    public async Task WatchConversation(Guid conversationId)
    {
        await chat.RequireStaffAsync(Context.User, Context.ConnectionAborted);
        if (!await chat.ExistsAsync(conversationId, Context.ConnectionAborted))
            throw new HubException("Không tìm thấy cuộc trò chuyện.");
        if (Context.Items.TryGetValue("conversation", out var old) && old is Guid previous)
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, ConversationGroup(previous), Context.ConnectionAborted);
        await Groups.AddToGroupAsync(Context.ConnectionId, ConversationGroup(conversationId), Context.ConnectionAborted);
        Context.Items["conversation"] = conversationId;
    }

    public Task<ChatMessageDto> SendGuestMessage(Guid clientMessageId, string content)
        => chat.SendAsync(GuestId(), clientMessageId, content, null, Context.ConnectionAborted);

    [Authorize]
    public async Task<ChatMessageDto> SendStaffMessage(Guid conversationId, Guid clientMessageId, string content)
    {
        var staff = await chat.RequireStaffAsync(Context.User, Context.ConnectionAborted);
        return await chat.SendAsync(conversationId, clientMessageId, content, staff, Context.ConnectionAborted);
    }

    [Authorize]
    public async Task SetResolved(Guid conversationId, bool resolved)
    {
        var staff = await chat.RequireStaffAsync(Context.User, Context.ConnectionAborted);
        await chat.SetResolvedAsync(conversationId, resolved, staff, Context.ConnectionAborted);
    }

    public Task ReadMine(int lastMessageId)
        => chat.MarkReadAsync(GuestId(), lastMessageId, false, Context.ConnectionAborted);

    [Authorize]
    public async Task ReadConversation(Guid conversationId, int lastMessageId)
    {
        await chat.RequireStaffAsync(Context.User, Context.ConnectionAborted);
        await chat.MarkReadAsync(conversationId, lastMessageId, true, Context.ConnectionAborted);
    }
}
