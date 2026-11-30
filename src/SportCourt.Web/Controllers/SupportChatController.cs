using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Services.Chat;

namespace SportCourt.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SupportChatController(ChatSession session, ChatService chat, SportCourtDbContext db) : Controller
{
    [Authorize]
    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> Session(CancellationToken ct)
    {
        var id = session.GetOrCreate(HttpContext);
        var unread = await db.ChatMessages.CountAsync(message => message.ConversationId == id && message.StaffUserId != null &&
            db.ChatConversations.Any(conversation => conversation.Id == id && message.Id > conversation.GuestReadMessageId), ct);
        return Json(new { conversationId = id, unreadCount = unread });
    }

    [HttpGet]
    public async Task<IActionResult> Mine(int? beforeId, CancellationToken ct)
    {
        var id = session.Read(HttpContext);
        return id is null ? BadRequest() : Json(await chat.HistoryAsync(id.Value, beforeId, ct));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Inbox(int offset, CancellationToken ct)
    {
        await chat.RequireStaffAsync(User, ct);
        return Json(await chat.InboxAsync(offset, ct));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> History(Guid conversationId, int? beforeId, CancellationToken ct)
    {
        await chat.RequireStaffAsync(User, ct);
        return !await chat.ExistsAsync(conversationId, ct) ? NotFound() : Json(await chat.HistoryAsync(conversationId, beforeId, ct));
    }
}
