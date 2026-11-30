using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SportCourt.Web.Models;
using SportCourt.Web.Services.Chat;

namespace SportCourt.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SupportChatController(ChatSession session, ChatService chat) : Controller
{
    [Authorize]
    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> Session(CancellationToken ct)
    {
        var id = session.GetOrCreate(HttpContext);
        return Json(await chat.SessionAsync(id, ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start([FromForm] ChatContactInput input, CancellationToken ct)
    {
        var id = session.Read(HttpContext);
        if (id is null) return BadRequest(new { message = "Không nhận được cookie chat. Vui lòng cho phép cookie của trang và tải lại." });
        try { return Json(await chat.SaveContactAsync(id.Value, input, ct)); }
        catch (HubException error) { return BadRequest(new { message = error.Message }); }
    }

    [HttpGet]
    public async Task<IActionResult> Mine(int? beforeId, CancellationToken ct)
    {
        var id = session.Read(HttpContext);
        return id is null ? BadRequest() : Json(await chat.HistoryAsync(id.Value, beforeId, ct));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Inbox(int offset, string? search, string? state, CancellationToken ct)
    {
        await chat.RequireStaffAsync(User, ct);
        try { return Json(await chat.InboxAsync(offset, search, state, ct)); }
        catch (HubException error) { return BadRequest(new { message = error.Message }); }
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Details(Guid conversationId, CancellationToken ct)
    {
        await chat.RequireStaffAsync(User, ct);
        var result = await chat.DetailsAsync(conversationId, ct);
        return result is null ? NotFound() : Json(result);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> History(Guid conversationId, int? beforeId, CancellationToken ct)
    {
        await chat.RequireStaffAsync(User, ct);
        return !await chat.ExistsAsync(conversationId, ct) ? NotFound() : Json(await chat.HistoryAsync(conversationId, beforeId, ct));
    }
}
