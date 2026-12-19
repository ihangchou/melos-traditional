using System.Runtime.CompilerServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Classes.Utils;

namespace AFMediaBar.Classes.Services;

internal sealed class AppleMusicTrackHandover
{
    private string? _recording;
    private string _album = "";
    private (double Position, double Duration, DateTimeOffset Stamp) _accepted;
    private DateTimeOffset? _deadline;
    internal void Reset() { _recording = null; _album = ""; _accepted = default; _deadline = null; }

    internal bool ShouldWait(string recording, string album, double position, double duration,
        DateTimeOffset stamp, DateTimeOffset now)
    {
        if (_recording != recording || MediaSnapshotBuilder.AppleArtworkEditionChanged(_album, album))
        {
            _deadline = _recording is not null && _accepted.Duration > 0 ? now.AddSeconds(2) : null;
            _recording = recording;
        }
        if (album.Length > 0) _album = album;
        if (duration <= 0) return true;
        if (_deadline is { } deadline && now < deadline)
        {
            bool oldStamp = stamp != default && stamp <= _accepted.Stamp;
            bool sameSample = Math.Abs(duration - _accepted.Duration) < 0.5 &&
                Math.Abs(position - _accepted.Position) < 0.5;
            if (oldStamp || sameSample) return true;
        }
        _deadline = null;
        _accepted = (position, duration, stamp);
        return false;
    }

    // Apple may supply the previous sleeve re-encoded as a lower-resolution
    // thumbnail while SMTC already publishes the new title and album.
    private const int SampleSize = 12;
    private sealed record SleeveSample(byte[]? Pixels);
    private static readonly ConditionalWeakTable<BitmapSource, SleeveSample> Samples = new();

    internal static bool IsOutgoingArtwork(ImageSource candidate, ImageSource? outgoing)
    {
        if (ReferenceEquals(candidate, outgoing) ||
            (ArtworkLoader.TryGetThumbnailHash(candidate, out var candidateHash) &&
             ArtworkLoader.TryGetThumbnailHash(outgoing, out var outgoingHash) &&
             candidateHash != 0 && candidateHash == outgoingHash)) return true;
        if (candidate is not BitmapSource a || outgoing is not BitmapSource b ||
            Math.Abs(a.Width / a.Height - b.Width / b.Height) > .065) return false;
        var x = Samples.GetValue(a, static v => Sample(v)).Pixels;
        var y = Samples.GetValue(b, static v => Sample(v)).Pixels;
        if (x is null || y is null || x.Length != y.Length) return false;
        int diff = 0, close = 0, min = 255, max = 0;
        for (int j = 0; j < x.Length; j += 4)
        {
            int d = Math.Abs(x[j] - y[j]) + Math.Abs(x[j + 1] - y[j + 1]) + Math.Abs(x[j + 2] - y[j + 2]);
            diff += d;
            if (d <= 48) close++;
            int luma = (x[j] + 2 * x[j + 1] + x[j + 2]) / 4;
            min = Math.Min(min, luma); max = Math.Max(max, luma);
        }
        int count = x.Length / 4;
        return max - min >= 32 && diff < 25 * count && close >= .88 * count;
    }

    private static SleeveSample Sample(BitmapSource image)
    {
        try
        {
            if (image.PixelWidth < SampleSize || image.PixelHeight < SampleSize) return new(null);
            var small = new TransformedBitmap(image, new ScaleTransform(
                (double)SampleSize / image.PixelWidth, (double)SampleSize / image.PixelHeight));
            var converted = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
            int stride = converted.PixelWidth * 4;
            byte[] pixels = new byte[stride * converted.PixelHeight];
            converted.CopyPixels(pixels, stride, 0);
            return new(pixels);
        }
        catch (ArgumentException) { return new(null); }
        catch (InvalidOperationException) { return new(null); }
        catch (NotSupportedException) { return new(null); }
    }
}