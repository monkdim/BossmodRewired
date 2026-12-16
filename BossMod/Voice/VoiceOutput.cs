using System.IO;
using System.Threading;
using NAudio.Wave;

namespace BossMod;

// A single worker owns the endpoint and decoder. No decoding, waits or device setup on the game thread.
public sealed class VoiceOutput : IDisposable
{
    public const int PreviewPriority = 101;
    private sealed record Request(string Clip, int Priority, float Volume, bool Level, long At);
    private readonly object _gate = new();
    private Thread? _thread;
    private Request? _current;
    private bool _done;
    private volatile string _error = "";
    public string Error => _error;
    public bool Busy { get { lock (_gate) return _current is { Priority: not PreviewPriority }; } }

    public bool Play(string clip, int priority, float volume, bool level = true)
    {
        if (!float.IsFinite(volume) || volume <= 0) return false;
        lock (_gate)
        {
            // Manual previews can replace one another but never block an in-combat instruction.
            if (_done || _current is { Priority: not PreviewPriority } active && (priority == PreviewPriority || active.Priority >= priority)) return false;
            _current = new(clip, priority, Math.Clamp(volume, 0, 1.5f), level, Environment.TickCount64);
            if (_thread == null)
            {
                _thread = new Thread(Run) { IsBackground = true, Name = "Rewired voice" };
                _thread.Start();
            }
            Monitor.Pulse(_gate);
            return true;
        }
    }

    public void Stop()
    {
        lock (_gate) { _current = null; Monitor.Pulse(_gate); }
    }

    private void Run()
    {
        while (true)
        {
            Request req;
            lock (_gate)
            {
                while (!_done && _current == null) Monitor.Wait(_gate);
                if (_done) return;
                req = _current!;
            }
            try
            {
                PlayOne(req);
                _error = "";
            }
            catch (Exception e) { _error = $"{Path.GetFileName(req.Clip)} could not play. {e.Message}"; }
            lock (_gate)
                if (ReferenceEquals(req, _current)) _current = null;
        }
    }

    private void PlayOne(Request req)
    {
        if (!VoicePack.Usable(new FileInfo(req.Clip))) throw new IOException("Refresh the recording list.");
        using var reader = new MediaFoundationReader(req.Clip);
        if (reader.TotalTime.TotalSeconds is <= 0 or > 6 || reader.WaveFormat.Channels is < 1 or > 2)
            throw new InvalidDataException("Use a mono or stereo clip up to six seconds.");
        // Change this clip's samples only. Device and game volume are never adjusted.
        using var audio = new VoiceSamples(reader.ToSampleProvider(), req.Volume, req.Level);
        using var output = new WasapiOut(NAudio.CoreAudioApi.AudioClientShareMode.Shared, false, 60);
        output.Init(audio.ToWaveProvider16());
        lock (_gate)
            if (_done || !ReferenceEquals(req, _current) || req.Priority < PreviewPriority && Environment.TickCount64 - req.At > 900) return;
        output.Play();
        var end = Environment.TickCount64 + 6250;
        while (output.PlaybackState == PlaybackState.Playing && Environment.TickCount64 < end)
            lock (_gate)
            {
                if (_done || !ReferenceEquals(req, _current)) break;
                Monitor.Wait(_gate, 25);
            }
        output.Stop();
    }

    public void Dispose()
    {
        lock (_gate) { _done = true; _current = null; Monitor.Pulse(_gate); }
        _thread?.Join(1500);
    }
}
