using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;

namespace BossMod;

// Independent of game state so the same transport can be exercised with saved evidence and two clients.
public sealed class VerifiedUploadClient(HttpClient http, Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;
    private sealed record Receipt(string Sha256, string Endpoint);

    public async Task<string> SendAsync(byte[] bytes, string endpoint, string? receiptPath, Func<bool> enabled, CancellationToken token)
    {
        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
        CheckEnabled();
        if (receiptPath != null)
        {
            try
            {
                var receipt = JsonSerializer.Deserialize<Receipt>(await File.ReadAllBytesAsync(receiptPath, token));
                if (receipt?.Sha256 == sha && receipt.Endpoint == endpoint)
                    return "already verified";
            }
            catch (IOException) { }
            catch (JsonException) { }
        }

        for (var attempt = 0; ; ++attempt)
        {
            CheckEnabled();
            var wait = TimeSpan.FromSeconds(Math.Min(60, 2 << attempt) + Random.Shared.NextDouble());
            try
            {
                using var body = new ByteArrayContent(bytes);
                body.Headers.ContentType = new("application/json");
                using var response = await http.PostAsync(endpoint, body, token).ConfigureAwait(false);
                var reply = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    var retryAfter = response.Headers.RetryAfter;
                    var requested = retryAfter?.Delta ?? (retryAfter?.Date - DateTimeOffset.UtcNow);
                    if (requested is { } backoff && backoff > wait)
                        wait = backoff; // Honor service cooldowns, including GitHub's rate-limit reset.
                    var message = $"Upload HTTP {(int)response.StatusCode}: {reply[..Math.Min(reply.Length, 300)]}";
                    if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
                        throw new HttpRequestException(message, null, response.StatusCode);
                    throw new InvalidDataException(message);
                }

                using var acknowledgement = JsonDocument.Parse(reply);
                if (acknowledgement.RootElement.GetProperty("sha256").GetString() != sha)
                    throw new InvalidDataException("Upload receipt checksum mismatch");
                CheckEnabled();
                if (receiptPath != null)
                {
                    var temporary = receiptPath + ".tmp";
                    await File.WriteAllBytesAsync(temporary, JsonSerializer.SerializeToUtf8Bytes(new Receipt(sha, endpoint)), token);
                    File.Move(temporary, receiptPath, true);
                }
                return reply;
            }
            catch (HttpRequestException) when (attempt < 5) { }
            catch (OperationCanceledException) when (!token.IsCancellationRequested && attempt < 5) { }
            CheckEnabled();
            // Sharing can be turned off while waiting for a long service cooldown.
            while (wait > TimeSpan.Zero)
            {
                CheckEnabled();
                var slice = wait > TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : wait;
                await _delay(slice, token).ConfigureAwait(false);
                wait -= slice;
            }
        }

        void CheckEnabled()
        {
            token.ThrowIfCancellationRequested();
            if (!enabled()) throw new OperationCanceledException("Sharing disabled");
        }
    }
}
