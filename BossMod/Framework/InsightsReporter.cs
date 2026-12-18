using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace BossMod;

// Gated by complete replay sharing. Never reuse replay identifiers, member IDs or static credentials.
public sealed class InsightsReporter(string directory, HttpMessageHandler? handler = null) : IDisposable
{
    private const string Endpoint = "https://bossmod-rewired-insights.dimaggio-colby.workers.dev/event";
    private readonly HttpClient _client = new(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(8) };
    private readonly string _path = Path.Combine(directory, "insights-month.txt");
    private readonly HashSet<(int Duty, string Features)> _sent = [];
    private CancellationTokenSource? _stop;
    private string _day = "";
    private long _next;
    private Task<bool>? _pending;
    private (int Duty, string Features) _last;

    public void Disable()
    {
        if (_stop == null) return;
        _stop.Cancel();
        _stop.Dispose();
        _stop = null;
        _pending = null;
        _sent.Clear();
        _next = 0;
        Forget();
    }

    public void Forget()
    {
        try { lock (_gate) File.Delete(_path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // Called from the framework thread. Poll the completed task without blocking a frame.
    public void Tick(bool enabled, bool playing, int duty, Func<string[]> switches, string version, DateTime utc, long now)
    {
        if (!enabled) { Disable(); return; }
        _stop ??= new();
        if (!playing || now < _next || _pending is { IsCompleted: false }) return;
        _next = now + 15000;
        if (_pending != null)
        {
            var ok = _pending.IsCompletedSuccessfully && _pending.Result;
            _pending = null;
            if (!ok) { _next = now + 300000; return; }
            _sent.Add(_last);
        }
        var day = utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (day != _day) { _day = day; _sent.Clear(); }
        var features = switches();
        _last = (duty, string.Join(',', features));
        if (_sent.Contains(_last)) return;
        var cancellation = _stop.Token;
        _pending = Task.Run(() => Send(day, version, duty, features, cancellation), cancellation);
    }

    private readonly object _gate = new();
    private async Task<bool> Send(string day, string version, int duty, string[] features, CancellationToken token)
    {
        try
        {
            string key;
            lock (_gate)
            {
                token.ThrowIfCancellationRequested();
                var month = day[..7] + "/";
                var stored = File.Exists(_path) ? File.ReadAllText(_path) : "";
                if (stored.StartsWith(month, StringComparison.Ordinal) && stored.Length == 40 && stored[8..].All(char.IsAsciiHexDigit))
                    key = stored[8..];
                else
                {
                    key = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
                    File.WriteAllText(_path, month + key);
                }
            }
            using var response = await _client.PostAsJsonAsync(Endpoint, new { day, key, version, duty, features }, token).ConfigureAwait(false);
            return response.StatusCode == System.Net.HttpStatusCode.NoContent;
        }
        catch (Exception) { return false; } // Never log the request body or affect gameplay.
    }

    public void Dispose()
    {
        _stop?.Cancel();
        _stop?.Dispose();
        _client.Dispose();
    }
}
