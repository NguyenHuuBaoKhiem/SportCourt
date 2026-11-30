using Microsoft.Extensions.Caching.Memory;

namespace SportCourt.Web.Services.Chat;

public sealed class ChatSendLimiter(IMemoryCache cache)
{
    private sealed class Window
    {
        public readonly Queue<DateTimeOffset> Sent = new();
    }

    public bool Allow(string sender)
    {
        // GetOrCreate alone can create two counters on simultaneous first sends.
        Window window;
        lock (cache)
        {
            window = cache.GetOrCreate("chat-send:" + sender, entry =>
            {
                entry.SlidingExpiration = TimeSpan.FromMinutes(1);
                return new Window();
            })!;
        }
        lock (window)
        {
            var now = DateTimeOffset.UtcNow;
            while (window.Sent.TryPeek(out var sent) && now - sent >= TimeSpan.FromSeconds(10))
                window.Sent.Dequeue();
            if (window.Sent.Count >= 12) return false;
            window.Sent.Enqueue(now);
            return true;
        }
    }
}
