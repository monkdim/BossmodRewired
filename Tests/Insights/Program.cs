using System.Collections.Concurrent;
using System.Text.Json;
using BossMod;

var dir = Directory.CreateTempSubdirectory();
try
{
    var handler = new Capture();
    using var reporter = new InsightsReporter(dir.FullName, handler);
    var day = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
    long now = 0;
    void Tick(bool enabled = true, bool playing = true, int duty = 87)
        => reporter.Tick(enabled, playing, duty, () => ["voice"], "1.41.0.0", day, now += 20000);
    void Check(bool result) { if (!result) throw new Exception("Failed at tick " + now); }
    async Task<string> Sent(int count)
    {
        for (int i = 0; handler.Messages.Count < count && i < 100; i++) await Task.Delay(20);
        await Task.Delay(30);
        Check(handler.Messages.Count == count);
        var payload = handler.Messages.Last();
        Check(payload.EnumerateObject().Select(p => p.Name).Order().SequenceEqual(["day", "duty", "features", "key", "version"]));
        return payload.GetProperty("key").GetString()!;
    }
    Tick(false); Tick(playing:false);
    Check(handler.Messages.IsEmpty && dir.GetFiles().Length == 0);
    Tick(); var first = await Sent(1);
    Tick(); Tick(); await Sent(1);
    Tick(duty:99); Check(await Sent(2) == first);
    day = day.AddDays(1); Tick(); Check(await Sent(3) == first);
    day = day.AddMonths(1); Tick(); var second = await Sent(4); Check(second != first);
    Tick(false); Check(dir.GetFiles().Length == 0);
    Tick(); Check(await Sent(5) != second);
    Console.WriteLine("Consent, payload, daily deduplication, duty changes, month rotation and opt-out passed.");
}
finally { dir.Delete(true); }

sealed class Capture : HttpMessageHandler
{
    public readonly ConcurrentQueue<JsonElement> Messages = new();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        Messages.Enqueue(JsonSerializer.Deserialize<JsonElement>(await req.Content!.ReadAsStringAsync(ct)));
        return new(System.Net.HttpStatusCode.NoContent);
    }
}
