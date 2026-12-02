using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BossMod;

if (args.Length > 0 && args[0] == "--live")
{
    // Two independent clients and receipt folders, using already-anonymized evidence only.
    var endpoint = args[1];
    var output = Path.GetFullPath(args[6]);
    Directory.CreateDirectory(output);
    await Task.WhenAll(Upload("one", args[2], args[3]), Upload("two", args[4], args[5]));
    Console.WriteLine("Both recording uploads acknowledged and checksummed.");
    return;

    async Task Upload(string client, string manifestPath, string summaryPath)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        var transport = new VerifiedUploadClient(http);
        using var manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(manifestPath));
        var parts = manifest.RootElement.GetProperty("evidence").GetProperty("parts").EnumerateArray()
            .Select(p => Path.Combine(Path.GetDirectoryName(manifestPath)!, p.GetProperty("file").GetString()!)).Append(manifestPath).Append(summaryPath).ToArray();
        var folder = Path.Combine(output, client); Directory.CreateDirectory(folder);
        foreach (var path in parts)
        {
            var reply = await transport.SendAsync(await File.ReadAllBytesAsync(path), endpoint,
                Path.Combine(folder, Path.GetFileName(path) + ".receipt"), () => true, CancellationToken.None);
            Console.WriteLine($"{client}: {Path.GetFileName(path)} {reply}");
        }
    }
}

var checks = 0;
void Check(bool value, string reason) { ++checks; if (!value) throw new Exception(reason); }
var directory = Path.Combine(Path.GetTempPath(), "rewired-upload-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
var bytes = Encoding.UTF8.GetBytes("actual bytes including unicode \u2605");
var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
HttpResponseMessage Ack(string sha) => new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { sha256 = sha })) };
var calls = 0;
var waits = TimeSpan.Zero;
using var handler = new Handler(async request => {
    ++calls;
    Check((await request.Content!.ReadAsByteArrayAsync()).SequenceEqual(bytes), "exact request bytes preserved");
    if (calls == 1) return new(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("error code: 1102"), Headers = { RetryAfter = new(TimeSpan.FromSeconds(7)) } };
    if (calls == 2) return new(HttpStatusCode.TooManyRequests) { Content = new StringContent("busy"), Headers = { RetryAfter = new(TimeSpan.FromSeconds(9)) } };
    return Ack(hash);
});
using var httpTest = new HttpClient(handler);
var uploader = new VerifiedUploadClient(httpTest, (wait, _) => { waits += wait; return Task.CompletedTask; });
var receipt = Path.Combine(directory, "part.receipt");
await uploader.SendAsync(bytes, "https://relay.invalid/submit", receipt, () => true, CancellationToken.None);
Check(calls == 3 && waits >= TimeSpan.FromSeconds(16), "retry 503/429 and honor service cooldown");
Check(File.Exists(receipt), "persist acknowledged chunk");
await uploader.SendAsync(bytes, "https://relay.invalid/submit", receipt, () => true, CancellationToken.None);
Check(calls == 3, "resume skips acknowledged chunk");
await uploader.SendAsync(bytes, "https://other.invalid/submit", receipt, () => true, CancellationToken.None);
Check(calls == 4, "changing destination invalidates receipt");
await File.WriteAllTextAsync(receipt, "corrupt");
await uploader.SendAsync(bytes, "https://relay.invalid/submit", receipt, () => true, CancellationToken.None);
Check(calls == 5, "corrupt receipt reuploads safely");

var badCalls = 0;
using var badHttp = new HttpClient(new Handler(_ => { ++badCalls; return Task.FromResult(Ack(new string('0', 64))); }));
var bad = new VerifiedUploadClient(badHttp);
var missing = Path.Combine(directory, "bad.receipt");
try { await bad.SendAsync(bytes, "https://relay.invalid/submit", missing, () => true, CancellationToken.None); throw new Exception("accepted bad checksum"); }
catch (InvalidDataException) { ++checks; }
Check(!File.Exists(missing) && badCalls == 1, "bad checksum is never acknowledged or retried blindly");

var enabled = true;
using var busyHttp = new HttpClient(new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("busy") })));
var busy = new VerifiedUploadClient(busyHttp, (_, _) => { enabled = false; return Task.CompletedTask; });
try { await busy.SendAsync(bytes, "https://relay.invalid/submit", missing, () => enabled, CancellationToken.None); throw new Exception("ignored opt-out"); }
catch (OperationCanceledException) { ++checks; }
Check(!File.Exists(missing), "opt-out during cooldown leaves no success marker");

using var rejectHttp = new HttpClient(new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("invalid") })));
var reject = new VerifiedUploadClient(rejectHttp, (_, _) => throw new Exception("permanent rejection retried"));
try { await reject.SendAsync(bytes, "https://relay.invalid/submit", missing, () => true, CancellationToken.None); throw new Exception("accepted invalid upload"); }
catch (InvalidDataException) { ++checks; }

using var cts = new CancellationTokenSource(); cts.Cancel();
try { await uploader.SendAsync(bytes, "https://relay.invalid/submit", receipt, () => true, cts.Token); throw new Exception("ignored cancellation"); }
catch (OperationCanceledException) { ++checks; }
var permanentBusyCalls = 0;
using var exhaustedHttp = new HttpClient(new Handler(_ => { ++permanentBusyCalls; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("busy") }); }));
var exhausted = new VerifiedUploadClient(exhaustedHttp, (_, _) => Task.CompletedTask);
try { await exhausted.SendAsync(bytes, "https://relay.invalid/submit", missing, () => true, CancellationToken.None); throw new Exception("acknowledged failed transfer"); }
catch (HttpRequestException) { ++checks; }
Check(permanentBusyCalls == 6 && !File.Exists(missing), "retries are bounded and exhaustion leaves recording pending");

var changedCalls = 0;
using var changedHttp = new HttpClient(new Handler(async r => { ++changedCalls; return Ack(Convert.ToHexStringLower(SHA256.HashData(await r.Content!.ReadAsByteArrayAsync()))); }));
var changed = new VerifiedUploadClient(changedHttp);
await changed.SendAsync(bytes, "https://relay.invalid/submit", receipt, () => true, CancellationToken.None);
await changed.SendAsync("changed"u8.ToArray(), "https://relay.invalid/submit", receipt, () => true, CancellationToken.None);
Check(changedCalls == 1, "changed bytes invalidate the prior receipt");
Console.WriteLine($"{checks} upload transport checks passed.");

sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
}
