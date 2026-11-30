using System.Net;
using System.Text.RegularExpressions;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services.Chat;

var connection = Environment.GetEnvironmentVariable("SPORTCOURT_TEST_CONNECTION")
    ?? throw new InvalidOperationException("Set SPORTCOURT_TEST_CONNECTION to the local SportCourtManager database.");
var target = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection);
if (target.InitialCatalog != "SportCourtManager" || target.DataSource != "127.0.0.1,14333")
    throw new InvalidOperationException("Chat checks only run against local SportCourtManager.");
var baseUri = new Uri(args.FirstOrDefault() ?? "http://127.0.0.1:5274");
if (!baseUri.IsLoopback || baseUri.Scheme != "http") throw new InvalidOperationException("Use a loopback HTTP test server.");
var options = new DbContextOptionsBuilder<SportCourtDbContext>().UseSqlServer(connection).Options;
SportCourtDbContext OpenDb() => new(options);
var tag = "chatcheck_" + Guid.NewGuid().ToString("N");
var password = Guid.NewGuid().ToString("N") + "!Test";
var conversationIds = new List<Guid>();
var checks = 0;
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAILED: " + name);
    checks++; Console.WriteLine("PASS CHAT: " + name);
}
async Task Reject(Func<Task> action, string name)
{
    try { await action(); }
    catch (InvalidOperationException) { Check(true, name); return; }
    throw new Exception("FAILED: " + name);
}
(HttpClient Client, CookieContainer Cookies) Client()
{
    var cookies = new CookieContainer();
    return (new HttpClient(new HttpClientHandler { CookieContainer = cookies, AllowAutoRedirect = false }) { BaseAddress = baseUri }, cookies);
}
async Task<JsonElement> GetJson(HttpClient http, string route)
{
    var response = await http.GetAsync(route);
    response.EnsureSuccessStatusCode();
    using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    return payload.RootElement.Clone();
}
async Task<Guid> Session(HttpClient http)
{
    var result = await GetJson(http, "/SupportChat/Session");
    var id = result.GetProperty("conversationId").GetGuid();
    conversationIds.Add(id); return id;
}

var staffId = 0;
var (guest, guestCookies) = Client();
var (other, otherCookies) = Client();
var (staff, staffCookies) = Client();
try
{
    await using (var db = OpenDb())
    {
        var user = new StaffUser { UserName = tag, DisplayName = tag, CreatedAt = DateTimeOffset.UtcNow };
        user.PasswordHash = new PasswordHasher<StaffUser>().HashPassword(user, password);
        db.StaffUsers.Add(user); await db.SaveChangesAsync(); staffId = user.Id;
    }
    Check(ChatService.ValidateContent("  Xin chào\r\nSportCourt  ") == "Xin chào\nSportCourt", "message whitespace is normalized");
    foreach (var invalid in new[] { "   ", new string('x', 1001), "bad\u0000message" })
    {
        var rejected = false;
        try { ChatService.ValidateContent(invalid); }
        catch (Microsoft.AspNetCore.SignalR.HubException) { rejected = true; }
        Check(rejected, "invalid message content rejected");
    }
    var id = await Session(guest);
    var otherId = await Session(other);
    Check(id != otherId && id != Guid.Empty, "separate browser sessions have separate conversations");
    Check((await GetJson(guest, "/SupportChat/Session")).GetProperty("conversationId").GetGuid() == id,
        "session survives repeated requests");
    var cookie = guestCookies.GetCookies(baseUri)[".SportCourt.Chat"];
    Check(cookie is { HttpOnly: true } && !cookie.Value.Contains(id.ToString("N")), "guest cookie is HttpOnly and protected");
    Check((await guest.GetAsync("/SupportChat/Inbox")).StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized,
        "anonymous customer cannot read staff inbox");
    Check((await guest.GetAsync("/SupportChat/History?conversationId=" + otherId)).StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized,
        "anonymous customer cannot request another conversation history");

    var login = await staff.GetStringAsync("/StaffAuth/Login");
    var token = Regex.Match(login, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    var signedIn = await staff.PostAsync("/StaffAuth/Login", new FormUrlEncodedContent(new Dictionary<string, string>
    {
        ["UserName"] = tag, ["Password"] = password, ["__RequestVerificationToken"] = token
    }));
    Check(signedIn.StatusCode == HttpStatusCode.Redirect, "staff signs in through normal login flow");
    await using var guestWire = await ChatWire.ConnectAsync(guest, guestCookies, baseUri);
    await using var otherWire = await ChatWire.ConnectAsync(other, otherCookies, baseUri);
    await using var staffWire = await ChatWire.ConnectAsync(staff, staffCookies, baseUri);
    await guestWire.InvokeAsync("WatchMine");
    await otherWire.InvokeAsync("WatchMine");
    await staffWire.InvokeAsync("WatchInbox");
    await Reject(() => guestWire.InvokeAsync("WatchInbox"), "guest cannot subscribe to the staff group");
    await Reject(() => guestWire.InvokeAsync("WatchConversation", otherId), "guest cannot join another conversation");

    var requestId = Guid.NewGuid();
    var sent = await guestWire.InvokeAsync("SendGuestMessage", requestId, "Xin hỗ trợ đặt sân " + tag);
    var message = JsonSerializer.Deserialize<ChatMessageDto>(sent, json)!;
    Check(!message.FromStaff && message.ConversationId == id, "guest sends into own conversation");
    var inboxEvent = await staffWire.EventAsync("InboxChanged");
    Check(inboxEvent is not null, "staff receives a realtime inbox notification");
    Check(await otherWire.EventAsync("MessageReceived", TimeSpan.FromMilliseconds(200)) is null, "other guest receives no message");
    var inbox = JsonSerializer.Deserialize<ChatInbox>(await GetJson(staff, "/SupportChat/Inbox"), json)!;
    Check(inbox.Conversations.Single(c => c.Id == id).UnreadCount == 1, "staff inbox counts unread guest messages");

    await staffWire.InvokeAsync("WatchConversation", id);
    var reply = JsonSerializer.Deserialize<ChatMessageDto>(
        await staffWire.InvokeAsync("SendStaffMessage", id, Guid.NewGuid(), "Nhân viên đang hỗ trợ bạn."), json)!;
    Check(reply.FromStaff && reply.SenderName == tag, "staff identity comes from authenticated account");
    var received = await guestWire.EventAsync("MessageReceived");
    while (received is not null && received.Value.GetProperty("arguments")[0].GetProperty("id").GetInt32() != reply.Id)
        received = await guestWire.EventAsync("MessageReceived");
    Check(received is not null, "customer receives staff reply over WebSocket");
    Check(await otherWire.EventAsync("MessageReceived", TimeSpan.FromMilliseconds(200)) is null, "staff reply stays private to the correct guest");

    var retried = await guestWire.InvokeAsync("SendGuestMessage", requestId, "Xin hỗ trợ đặt sân " + tag);
    Check(retried.GetProperty("id").GetInt32() == message.Id, "retry returns the original persisted message");
    await Reject(() => guestWire.InvokeAsync("SendGuestMessage", requestId, "Nội dung khác"), "same request ID cannot overwrite an existing message");
    await Reject(() => guestWire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "  "), "hub rejects blank messages");
    await Reject(() => guestWire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), new string('x', 1001)), "hub rejects oversized messages");
    await Reject(() => staffWire.InvokeAsync("SendStaffMessage", Guid.NewGuid(), Guid.NewGuid(), "test"), "staff cannot create a nonexistent guest conversation");
    var duplicate = Guid.NewGuid();
    await using var secondGuestWire = await ChatWire.ConnectAsync(guest, guestCookies, baseUri);
    await secondGuestWire.InvokeAsync("WatchMine");
    var simultaneous = await Task.WhenAll(
        guestWire.InvokeAsync("SendGuestMessage", duplicate, "Gửi lại khi kết nối chậm"),
        secondGuestWire.InvokeAsync("SendGuestMessage", duplicate, "Gửi lại khi kết nối chậm"));
    Check(simultaneous.Select(value => value.GetProperty("id").GetInt32()).Distinct().Count() == 1,
        "concurrent retries store exactly one message");
    await using (var db = OpenDb())
        Check(await db.ChatMessages.CountAsync(row => row.ConversationId == id) == 3, "database holds only distinct messages");
    var history = JsonSerializer.Deserialize<ChatHistory>(await GetJson(guest, "/SupportChat/Mine"), json)!;
    Check(history.Messages.Count == 3 && history.Messages.Any(row => row.Id == reply.Id), "history restores after reconnect");
    var unrelated = JsonSerializer.Deserialize<ChatHistory>(
        await GetJson(other, "/SupportChat/Mine?conversationId=" + id), json)!;
    Check(unrelated.Messages.Count == 0, "customer history always uses protected session identity");
    Check((await GetJson(guest, "/SupportChat/Session")).GetProperty("unreadCount").GetInt32() == 1,
        "customer unread count includes staff reply");
    await guestWire.InvokeAsync("ReadMine", history.Messages.Max(row => row.Id));
    Check((await GetJson(guest, "/SupportChat/Session")).GetProperty("unreadCount").GetInt32() == 0,
        "customer read tracking clears unread badge");
    await staffWire.InvokeAsync("ReadConversation", id, history.Messages.Max(row => row.Id));
    await staffWire.InvokeAsync("ReadConversation", id, 0);
    inbox = JsonSerializer.Deserialize<ChatInbox>(await GetJson(staff, "/SupportChat/Inbox"), json)!;
    Check(inbox.Conversations.Single(c => c.Id == id).UnreadCount == 0, "read tracking stays monotonic");

    await using (var db = OpenDb())
    {
        db.ChatMessages.AddRange(Enumerable.Range(0, 53).Select(index => new ChatMessage
        {
            ConversationId = id, ClientMessageId = Guid.NewGuid(), SenderName = tag,
            Content = "Tin lịch sử " + index, SentAt = DateTimeOffset.UtcNow
        }));
        await db.SaveChangesAsync();
    }
    var latest = JsonSerializer.Deserialize<ChatHistory>(await GetJson(guest, "/SupportChat/Mine"), json)!;
    var older = JsonSerializer.Deserialize<ChatHistory>(
        await GetJson(guest, "/SupportChat/Mine?beforeId=" + latest.Messages[0].Id), json)!;
    Check(latest.Messages.Count == 50 && latest.HasOlder && older.Messages.Count == 6 && !older.HasOlder,
        "history loads older messages without truncating saved conversation");
    Check(!latest.Messages.Select(row => row.Id).Intersect(older.Messages.Select(row => row.Id)).Any(),
        "history pages have no overlapping messages");
    var (flood, floodCookies) = Client();
    using (flood)
    {
        await Session(flood);
        await using var floodWire = await ChatWire.ConnectAsync(flood, floodCookies, baseUri);
        for (var index = 0; index < 12; index++)
            await floodWire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "Tin thử " + index);
        await Reject(() => floodWire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "Tin thử quá giới hạn"),
            "message flood limiter rejects excessive sends");
    }
    var (tampered, tamperedCookies) = Client();
    using (tampered)
    {
        tamperedCookies.Add(baseUri, new Cookie(".SportCourt.Chat", id.ToString("N"), "/"));
        Check((await tampered.GetAsync("/SupportChat/Mine")).StatusCode == HttpStatusCode.BadRequest,
            "forged cookie cannot read a conversation");
    }
    await using (var db = OpenDb())
        await db.StaffUsers.Where(user => user.Id == staffId).ExecuteUpdateAsync(set => set.SetProperty(user => user.IsActive, false));
    await Reject(() => staffWire.InvokeAsync("SendStaffMessage", id, Guid.NewGuid(), "Bị vô hiệu hóa"),
        "disabled staff account cannot send on an already-open connection");
    Console.WriteLine($"{checks} chat checks passed.");
}
finally
{
    guest.Dispose(); other.Dispose(); staff.Dispose();
    await using var cleanup = OpenDb();
    await cleanup.ChatMessages.Where(message => conversationIds.Contains(message.ConversationId)).ExecuteDeleteAsync();
    await cleanup.ChatConversations.Where(conversation => conversationIds.Contains(conversation.Id)).ExecuteDeleteAsync();
    await cleanup.StaffUsers.Where(user => user.Id == staffId && user.UserName == tag).ExecuteDeleteAsync();
}
