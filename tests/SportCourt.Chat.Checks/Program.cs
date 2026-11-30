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

async Task<HttpResponseMessage> Contact(HttpClient http, string name, string phone, bool csrf = true)
{
    var page = await http.GetStringAsync("/");
    var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
    var values = new Dictionary<string, string> { ["Name"] = name, ["Phone"] = phone };
    if (csrf) values["__RequestVerificationToken"] = token;
    return await http.PostAsync("/SupportChat/Start", new FormUrlEncodedContent(values));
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
    Check((await guest.GetStringAsync("/")).Contains("data-customer-chat"),
        "public page shows support bubble to an anonymous customer");
    Check((await staff.GetStringAsync("/")).Contains("data-customer-chat"),
        "staff authentication never hides support bubble on public pages");
    await using var guestWire = await ChatWire.ConnectAsync(guest, guestCookies, baseUri);
    await using var otherWire = await ChatWire.ConnectAsync(other, otherCookies, baseUri);
    await using var staffWire = await ChatWire.ConnectAsync(staff, staffCookies, baseUri);
    await guestWire.InvokeAsync("WatchMine");
    await otherWire.InvokeAsync("WatchMine");
    await staffWire.InvokeAsync("WatchInbox");
    await Reject(() => guestWire.InvokeAsync("WatchInbox"), "guest cannot subscribe to the staff group");
    await Reject(() => guestWire.InvokeAsync("WatchConversation", otherId), "guest cannot join another conversation");

    await Reject(() => guestWire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "Chưa đăng ký"),
        "hub requires a registered contact before sending");
    Check((await Contact(guest, "Nguyễn Minh Anh", "0912345678", false)).StatusCode == HttpStatusCode.BadRequest,
        "contact endpoint rejects missing antiforgery token");
    foreach (var invalid in new[] { ("A1", "0912345678"), ("Nguyễn Minh Anh", "0000000000"), ("Nguyễn Minh Anh", "abc0912345678"), ("  ", "0912345678"), (new string('a', 121), "0912345678") })
        Check((await Contact(guest, invalid.Item1, invalid.Item2)).StatusCode == HttpStatusCode.BadRequest,
            "server rejects invalid contact input");
    foreach (var invalidPhone in new[] { "091234567", "09123456789", "035612367812381237812738", "+84912345678", "84912345678", "0912 345 678", "0912-345-678", "0212345678", "02412345678", "0112345678", "1234567890", "０９１２３４５６７８", "0912345678\n", " 0912345678 " })
        Check((await Contact(guest, "Nguyễn Minh Anh", invalidPhone)).StatusCode == HttpStatusCode.BadRequest,
            "server rejects non-domestic, formatted or non-ten-digit phone: " + invalidPhone.Replace("\n", "\\n"));
    foreach (var validPhone in new[] { "0356123678", "0521234567", "0761234567", "0871234567", "0987654321" })
        Check(ChatService.IsValidContactPhone(validPhone), "domestic mobile prefix accepted: " + validPhone[..3]);
    Check((await Contact(guest, "  Nguyễn   Minh Anh  ", "0912345678")).IsSuccessStatusCode,
        "valid contact accepts a domestic ten-digit mobile phone");
    var profile = await GetJson(guest, "/SupportChat/Session");
    Check(profile.GetProperty("name").GetString() == "Nguyễn Minh Anh" && profile.GetProperty("phone").GetString() == "0912345678",
        "contact name and phone are normalized and persisted");
    Check((await Contact(other, "Trần Gia Bảo", "0912345678")).IsSuccessStatusCode,
        "same phone on another browser creates an independent contact");
    await using (var db = OpenDb())
        Check(await db.ChatConversations.CountAsync(c => (c.Id == id || c.Id == otherId) && c.GuestPhone == "0912345678") == 2,
            "phone is not an ownership credential or a unique conversation key");
    await Reject(() => guestWire.InvokeAsync("SetResolved", id, true), "guest cannot resolve staff conversations");

    var requestId = Guid.NewGuid();
    var sent = await guestWire.InvokeAsync("SendGuestMessage", requestId, "Xin hỗ trợ đặt sân " + tag);
    var message = JsonSerializer.Deserialize<ChatMessageDto>(sent, json)!;
    Check(!message.FromStaff && message.ConversationId == id && message.SenderName == "Nguyễn Minh Anh", "guest sends into own conversation");
    var inboxEvent = await staffWire.EventAsync("InboxChanged");
    Check(inboxEvent is not null, "staff receives a realtime inbox notification");
    Check(await otherWire.EventAsync("MessageReceived", TimeSpan.FromMilliseconds(200)) is null, "other guest receives no message");
    var inbox = JsonSerializer.Deserialize<ChatInbox>(await GetJson(staff, "/SupportChat/Inbox"), json)!;
    Check(inbox.Conversations.Single(c => c.Id == id).UnreadCount == 1 && inbox.Conversations.Single(c => c.Id == id).Name == "Nguyễn Minh Anh" && inbox.Conversations.Single(c => c.Id == id).Phone == "0912345678", "staff inbox counts unread guest messages");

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
    Check(await secondGuestWire.EventAsync("GuestReadChanged") is not null,
        "guest read receipt synchronizes other tabs of the same customer session");
    Check(await otherWire.EventAsync("GuestReadChanged", TimeSpan.FromMilliseconds(200)) is null,
        "read state events stay isolated from other customers");
    Check((await GetJson(guest, "/SupportChat/Session")).GetProperty("unreadCount").GetInt32() == 0,
        "customer read tracking clears unread badge");
    await staffWire.InvokeAsync("ReadConversation", id, history.Messages.Max(row => row.Id));
    await staffWire.InvokeAsync("ReadConversation", id, 0);
    inbox = JsonSerializer.Deserialize<ChatInbox>(await GetJson(staff, "/SupportChat/Inbox"), json)!;
    Check(inbox.Conversations.Single(c => c.Id == id).UnreadCount == 0, "read tracking stays monotonic");

    Check((await GetJson(staff, "/SupportChat/Inbox?search=0912345678")).GetProperty("conversations").EnumerateArray()
        .Any(c => c.GetProperty("id").GetGuid() == id), "staff can search contacts by phone");
    Check((await GetJson(staff, "/SupportChat/Inbox?search=" + Uri.EscapeDataString("+84 912 345"))).GetProperty("conversations").EnumerateArray()
        .Any(c => c.GetProperty("id").GetGuid() == id), "staff search accepts formatted international phone numbers");
    Check(!(await GetJson(staff, "/SupportChat/Inbox?search=0912345678")).GetProperty("conversations").EnumerateArray()
        .Any(c => c.GetProperty("id").GetGuid() == otherId), "empty contact does not clutter the staff inbox");
    Check((await staff.GetAsync("/SupportChat/Inbox?state=invalid")).StatusCode == HttpStatusCode.BadRequest,
        "inbox rejects unknown filters");
    Check((await Contact(guest, "Nguyễn Minh An", "0987654321")).IsSuccessStatusCode,
        "customer can correct own contact details");
    var unchangedHistory = JsonSerializer.Deserialize<ChatHistory>(await GetJson(guest, "/SupportChat/Mine"), json)!;
    Check(unchangedHistory.Messages.Single(m => m.Id == message.Id).SenderName == "Nguyễn Minh Anh",
        "contact edits preserve the sender snapshot on old messages");
    // Discard profile-change events before checking that labels stay staff-only.
    while (await guestWire.EventAsync("ConversationChanged", TimeSpan.FromMilliseconds(100)) is not null) { }
    await staffWire.InvokeAsync("SetResolved", id, true);
    Check((await GetJson(staff, "/SupportChat/Details?conversationId=" + id)).GetProperty("status").GetString() == "resolved",
        "staff can apply the internal resolved label");
    Check(!(await GetJson(guest, "/SupportChat/Session")).TryGetProperty("isResolved", out _),
        "guest session does not expose the internal staff label");
    Check(!(await guest.GetStringAsync("/")).Contains("data-chat-resolved"),
        "public widget does not render an internal-label banner");
    Check(await guestWire.EventAsync("ConversationChanged", TimeSpan.FromMilliseconds(200)) is null,
        "internal label changes are not broadcast to the customer");
    Check((await GetJson(staff, "/SupportChat/Inbox?state=resolved")).GetProperty("conversations").EnumerateArray()
        .Any(c => c.GetProperty("id").GetGuid() == id), "resolved filter includes internally labelled requests");
    var labelledReply = await staffWire.InvokeAsync("SendStaffMessage", id, Guid.NewGuid(), "Vẫn trả lời bình thường khi đã xử lý");
    Check(labelledReply.GetProperty("fromStaff").GetBoolean(), "staff can send while the resolved label is applied");
    Check((await GetJson(staff, "/SupportChat/Details?conversationId=" + id)).GetProperty("status").GetString() == "resolved",
        "staff reply does not change its manual label");
    await guestWire.InvokeAsync("SendGuestMessage", requestId, "Xin hỗ trợ đặt sân " + tag);
    Check((await GetJson(staff, "/SupportChat/Details?conversationId=" + id)).GetProperty("status").GetString() == "resolved",
        "retrying a message leaves the internal label unchanged");
    await staffWire.InvokeAsync("SetResolved", id, false);
    Check((await GetJson(staff, "/SupportChat/Details?conversationId=" + id)).GetProperty("status").GetString() != "resolved",
        "staff can remove its manual label");
    await staffWire.InvokeAsync("SetResolved", id, true);
    var labelledQuestion = await guestWire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "Tôi có câu hỏi mới");
    Check((await GetJson(staff, "/SupportChat/Details?conversationId=" + id)).GetProperty("status").GetString() == "resolved",
        "new customer message sends normally without changing the manual label");
    Check((await GetJson(staff, "/SupportChat/Inbox?state=unread")).GetProperty("conversations").EnumerateArray()
        .Any(c => c.GetProperty("id").GetGuid() == id), "new customer message remains unread even on a labelled request");
    var labelledHistory = await GetJson(guest, "/SupportChat/Mine");
    Check(labelledHistory.GetProperty("messages").EnumerateArray().Any(m => m.GetProperty("id").GetInt32() == labelledReply.GetProperty("id").GetInt32()),
        "customer receives the staff reply from a labelled request in history");
    await staffWire.InvokeAsync("SetResolved", id, false);
    Check((await GetJson(staff, "/SupportChat/Inbox?state=waiting")).GetProperty("conversations").EnumerateArray()
        .Any(c => c.GetProperty("id").GetGuid() == id), "removing the label reveals the latest waiting/replied state");
    await using (var db = OpenDb())
    {
        var failed = false;
        try { await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.ChatConversations SET GuestPhone = 'invalid' WHERE Id = {id}"); }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547) { failed = true; }
        Check(failed, "database constraint rejects malformed stored phone numbers");
        failed = false;
        try { await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.ChatConversations SET GuestPhone = '09123456789' WHERE Id = {id}"); }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547) { failed = true; }
        Check(failed, "database constraint rejects eleven-digit chat phones");
        failed = false;
        try { await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.ChatConversations SET ResolvedAt = SYSDATETIMEOFFSET(), ResolvedByStaffUserId = NULL WHERE Id = {id}"); }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547) { failed = true; }
        Check(failed, "database requires the staff identity when a request is resolved");
    }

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
    Check(latest.Messages.Count == 50 && latest.HasOlder && older.Messages.Count == 8 && !older.HasOlder,
        "history loads older messages without truncating saved conversation");
    Check(!latest.Messages.Select(row => row.Id).Intersect(older.Messages.Select(row => row.Id)).Any(),
        "history pages have no overlapping messages");
    var (flood, floodCookies) = Client();
    using (flood)
    {
        await Session(flood);
        Check((await Contact(flood, "Khách Thử", "0934567890")).IsSuccessStatusCode, "flood check has a valid registered contact");
        await using var floodWire = await ChatWire.ConnectAsync(flood, floodCookies, baseUri);
        for (var index = 0; index < 12; index++)
            await floodWire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "Tin thử " + index);
        await Reject(() => floodWire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "Tin thử quá giới hạn"),
            "message flood limiter rejects excessive sends");
    }
    var (legacy, legacyCookies) = Client();
    using (legacy)
    {
        var legacyId = await Session(legacy);
        await using (var db = OpenDb())
        {
            db.ChatConversations.Add(new ChatConversation { Id = legacyId, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            db.ChatMessages.Add(new ChatMessage { ConversationId = legacyId, ClientMessageId = Guid.NewGuid(), SenderName = "Khách cũ", Content = "Lịch sử trước migration", SentAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await using var wire = await ChatWire.ConnectAsync(legacy, legacyCookies, baseUri);
        await Reject(() => wire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "Chưa bổ sung thông tin"),
            "legacy anonymous conversation requires contact before its next send");
        Check((await Contact(legacy, "Lê Hoàng Minh", "0912345678")).IsSuccessStatusCode,
            "legacy conversation can add contact without losing its ID");
        var saved = JsonSerializer.Deserialize<ChatHistory>(await GetJson(legacy, "/SupportChat/Mine"), json)!;
        Check(saved.Messages.Count == 1 && saved.Messages[0].Content == "Lịch sử trước migration",
            "adding contact preserves all legacy messages");
        var sentAgain = await wire.InvokeAsync("SendGuestMessage", Guid.NewGuid(), "Thông tin đã đầy đủ");
        Check(sentAgain.GetProperty("senderName").GetString() == "Lê Hoàng Minh",
            "legacy guest can continue under its supplied name");
    }
    var (tampered, tamperedCookies) = Client();
    using (tampered)
    {
        tamperedCookies.Add(baseUri, new Cookie(".SportCourt.Chat", id.ToString("N"), "/"));
        Check((await tampered.GetAsync("/SupportChat/Mine")).StatusCode == HttpStatusCode.BadRequest,
            "forged cookie cannot read a conversation");
        Check((await Contact(tampered, "Khách Giả", "0912345678")).StatusCode == HttpStatusCode.BadRequest,
            "forged cookie cannot overwrite another contact");
    }
    await using (var db = OpenDb())
        await db.StaffUsers.Where(user => user.Id == staffId).ExecuteUpdateAsync(set => set.SetProperty(user => user.IsActive, false));
    await Reject(() => staffWire.InvokeAsync("SendStaffMessage", id, Guid.NewGuid(), "Bị vô hiệu hóa"),
        "disabled staff account cannot send on an already-open connection");
    await Reject(() => staffWire.InvokeAsync("SetResolved", id, true),
        "disabled staff cannot change a conversation status");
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
