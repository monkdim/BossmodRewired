using System.Buffers;
using System.IO;
using NAudio.Wave;

namespace BossMod;

// Decoded on the voice worker. Pool the short clip so a loud syllable can be
// anticipated without delaying the first word or changing other app volumes.
public sealed class VoiceSamples : ISampleProvider, IDisposable
{
    private readonly float[] _samples;
    private readonly int _count;
    private int _offset;
    private bool _released;
    public WaveFormat WaveFormat { get; }

    public VoiceSamples(ISampleProvider source, float volume, bool level)
    {
        WaveFormat = source.WaveFormat;
        var rate = WaveFormat.SampleRate;
        var channels = WaveFormat.Channels;
        if (rate is < 8000 or > 192000 || channels is < 1 or > 2)
            throw new InvalidDataException("Use a mono or stereo recording at 8–192 kHz.");
        var limit = 6 * rate * channels;
        _samples = ArrayPool<float>.Shared.Rent(limit + channels);
        try
        {
            int n;
            while ((n = source.Read(_samples, _count, Math.Min(8192, limit + channels - _count))) > 0)
            {
                _count += n;
                if (_count > limit) throw new InvalidDataException("Voice recording is longer than six seconds.");
            }
            if (_count == 0 || _count % channels != 0) throw new InvalidDataException("Incomplete voice recording.");
            Process(_samples.AsSpan(0, _count), rate, channels, volume, level);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        ObjectDisposedException.ThrowIf(_released, this);
        var n = Math.Min(_count - _offset, count);
        _samples.AsSpan(_offset, n).CopyTo(buffer.AsSpan(offset, n));
        _offset += n;
        return n;
    }

    public void Dispose()
    {
        if (_released) return;
        _released = true;
        ArrayPool<float>.Shared.Return(_samples, clearArray: true);
    }

    private static float SpeechGain(Span<float> audio, int rate, int channels)
    {
        // Measure speech in 20 ms windows. Silence and low room noise should
        // not boost the level of a take recorded with a long lead-in.
        var size = rate / 50 * channels;
        Span<float> power = stackalloc float[(audio.Length + size - 1) / size];
        float highest = 0;
        for (var i = 0; i < power.Length; i++)
        {
            var window = audio.Slice(i * size, Math.Min(size, audio.Length - i * size));
            float sum = 0;
            foreach (var x in window) sum += x * x;
            power[i] = sum / window.Length;
            highest = Math.Max(highest, power[i]);
        }
        if (highest < .0001f) return 1;
        float active = 0;
        int count = 0;
        foreach (var p in power)
            if (p >= highest * .003f) { active += p; count++; }
        return Math.Clamp(.34f / MathF.Sqrt(active / count), 1f, 4f);
    }

    private static void Process(Span<float> samples, int rate, int channels, float volume, bool level)
    {
        volume = float.IsFinite(volume) ? Math.Clamp(volume, 0, 1.5f) : 0;
        for (var i = 0; i < samples.Length; ++i)
            if (!float.IsFinite(samples[i])) samples[i] = 0;
        if (!level && volume <= 1)
        {
            for (var i = 0; i < samples.Length; ++i) samples[i] *= volume;
            return;
        }

        var gain = (level ? SpeechGain(samples, rate, channels) : 1) * Math.Max(1, volume);
        var output = Math.Min(1, volume);
        // Stereo-linked peaks. Interpolate gain between adjacent 5 ms blocks
        // with one block of lookahead and a gradual recovery after each peak.
        var block = rate / 200 * channels;
        var blocks = (samples.Length + block - 1) / block;
        Span<float> envelope = stackalloc float[blocks + 1];
        envelope.Fill(gain);
        for (int i = 0; i < blocks; ++i)
        {
            var window = samples.Slice(i * block, Math.Min(block, samples.Length - i * block));
            float peak = 0;
            foreach (var x in window) peak = Math.Max(peak, MathF.Abs(x));
            var ceiling = peak > 0 ? Math.Min(gain, 1.15f / peak) : gain;
            envelope[i] = Math.Min(envelope[i], ceiling);
            envelope[i + 1] = Math.Min(ceiling, envelope[i] + .18f * (gain - envelope[i]));
        }
        for (int i = 0; i < samples.Length; i += channels)
        {
            var b = i / block;
            var amplitude = float.Lerp(envelope[b], envelope[b + 1], (float)(i % block) / block);
            for (int j = i; j < i + channels; ++j)
            {
                var v = samples[j] * amplitude;
                var excess = MathF.Abs(v) - .72f;
                if (excess > 0) v = MathF.CopySign(.72f + .25f * MathF.Tanh(excess / .25f), v);
                samples[j] = v * output;
            }
        }
    }
}
