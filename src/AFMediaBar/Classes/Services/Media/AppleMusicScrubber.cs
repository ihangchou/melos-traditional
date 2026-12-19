using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using AFMediaBar.Classes.Models;
using Windows.Media.Control;

namespace AFMediaBar.Classes.Services;

/// <summary>
/// Apple Music reports a read-only SMTC position on Windows. Use only its own verified,
/// writable LCDScrubber accessibility range and confirm changes from the native media clock.
/// </summary>
internal sealed class AppleMusicScrubber
{
    private readonly object _gate = new();
    private (string Title, string Artist, double Duration) _key;
    private DateTimeOffset _checked;
    private bool _available, _probing;
    private readonly SemaphoreSlim _commands = new(1, 1);
    private static bool Supports(MediaSnapshot track) => track.IsConnected && NativeMediaTransport.IsAppleMusic(track.SourceId) &&
        track.Duration > 0 && !string.IsNullOrWhiteSpace(track.Title) && !string.IsNullOrWhiteSpace(track.Artist);

    internal bool Observe(MediaSnapshot track, Action refresh)
    {
        if (!Supports(track)) return false;
        var key = (track.Title, track.Artist, track.Duration);
        lock (_gate)
        {
            if (_key != key) { _key = key; _checked = default; _available = false; }
            if (!_probing && DateTimeOffset.UtcNow - _checked > TimeSpan.FromSeconds(5))
            {
                _probing = true;
                _ = Task.Run(() =>
                {
                    bool found = Find(track) is not null;
                    bool changed = false;
                    lock (_gate)
                    {
                        _probing = false;
                        if (_key == key) {
                            changed = _available != found; _available = found; _checked = DateTimeOffset.UtcNow;
                        }
                    }
                    if (changed) { AppLogService.Current?.Info("Transport", $"Apple Music LCDScrubber available={found}"); refresh(); }
                });
            }
            return _available && DateTimeOffset.UtcNow - _checked <= TimeSpan.FromSeconds(12);
        }
    }

    private sealed record Range(AutomationElement Element, RangeValuePattern Pattern, double Max, double Value, nint Window, int Pid);
    private static PropertyCondition Id(string id) => new(AutomationElement.AutomationIdProperty, id);
    private static string ArtistName(string value) =>
        AFMediaBar.Classes.Services.Lyrics.TrackMetadataNormalizer.StripArtistAlbumSuffix(value, AppleMusicTimeline.SourceId, null);

    private static string AlbumName(string subtitle)
    {
        foreach (var divider in new[] { " \u2014 ", " \u2013 ", " - " })
        {
            int index = subtitle.IndexOf(divider, StringComparison.Ordinal);
            if (index > 0) return subtitle[(index + divider.Length)..].Trim();
        }
        return "";
    }
    internal static bool MetadataMatches(string title, string subtitle, MediaSnapshot track) =>
        string.Equals(title.Trim(), track.Title.Trim(), StringComparison.OrdinalIgnoreCase) &&
        string.Equals(ArtistName(subtitle), ArtistName(track.Artist), StringComparison.OrdinalIgnoreCase) &&
        (AlbumName(subtitle).Length == 0 || AlbumName(track.Artist).Length == 0 ||
         string.Equals(AlbumName(subtitle), AlbumName(track.Artist), StringComparison.OrdinalIgnoreCase));

    private static Range? Find(MediaSnapshot track)
    {
        if (!Supports(track)) return null;
        try
        {
            var processes = Process.GetProcessesByName("AppleMusic");
            nint[] handles;
            try { handles = processes.Where(p => !p.HasExited && p.MainWindowHandle != 0).Select(p => p.MainWindowHandle).Distinct().ToArray(); }
            finally { foreach (var p in processes) p.Dispose(); }
            if (handles.Length != 1) return null;
            var w = AutomationElement.FromHandle(handles[0]);
            var lcd = w.FindFirst(TreeScope.Descendants, Id("TransportBar"))?.FindFirst(TreeScope.Descendants, Id("LCD"));
            if (lcd is null) return null;
            var labels = lcd.FindAll(TreeScope.Descendants, Id("ScrollingText"));
            if (labels.Count != 2 || !MetadataMatches(labels[0].Current.Name, labels[1].Current.Name, track)) return null;
            var slider = lcd.FindFirst(TreeScope.Descendants, Id("LCDScrubber"));
            if (slider is null || !slider.Current.IsEnabled ||
                !slider.TryGetCurrentPattern(RangeValuePattern.Pattern, out var obj)) return null;
            var pattern = (RangeValuePattern)obj;
            var r = pattern.Current;
            if (r.IsReadOnly || !double.IsFinite(r.Value) || !double.IsFinite(r.Maximum) ||
                Math.Abs(r.Minimum) > 0.1 || Math.Abs(r.Maximum - track.Duration) > 2) return null;
            return new(slider, pattern, r.Maximum, r.Value, handles[0], w.Current.ProcessId);
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or ElementNotEnabledException or COMException or InvalidOperationException or Win32Exception or ArgumentException) { return null; }
    }

    internal async Task<bool> SeekAsync(MediaSnapshot track, double position, Func<bool> stillSelected)
    {
        if (!Supports(track) || !double.IsFinite(position)) return false;
        await _commands.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!stillSelected()) return false;
            var sessions = await NativeMediaTransport.FindCurrentAsync(track.SourceId).ConfigureAwait(false);
            if (sessions.Length != 1 || !stillSelected()) return false;
            var native = sessions[0];
            var metadata = await native.TryGetMediaPropertiesAsync();
            if (metadata is null || !MetadataMatches(metadata.Title, metadata.Artist, track)) return false;
            // No UIA on the UI/rendering thread. Recheck recording and range immediately before changing it.
            double? target = await Task.Run<double?>(() => {
                var slider = Find(track);
                if (slider is null || !stillSelected()) return null;
                var actual = Math.Clamp(position, 0, slider.Max);
                return AppleMusicBackgroundSeek.TryRun(slider.Window, slider.Pid,
                    () => { if(!stillSelected()) return false; slider.Pattern.SetValue(actual); return true; }) ? actual : null;
            }).ConfigureAwait(false);
            if (!target.HasValue) return false;
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 18 && stillSelected(); i++)
            {
                await Task.Delay(100).ConfigureAwait(false);
                var observed = await NativeMediaTransport.FindCurrentAsync(track.SourceId).ConfigureAwait(false);
                if (observed.Length != 1) return false;
                var after = await observed[0].TryGetMediaPropertiesAsync();
                if (after is null || !MetadataMatches(after.Title, after.Artist, track) || !stillSelected()) return false;
                var t = observed[0].GetTimelineProperties();
                var raw = (t.Position - t.StartTime).TotalSeconds;
                var expected = target.Value + (track.IsPlaying ? clock.Elapsed.TotalSeconds : 0);
                if (Math.Abs(raw - target.Value) <= 1.1 || Math.Abs(raw - expected) <= 1.1)
                {
                    AppLogService.Current?.Info("Transport", $"Apple Music LCDScrubber seek target={target:F2} native={raw:F2}");
                    return true;
                }
            }
            return false;
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or ElementNotEnabledException or COMException or InvalidOperationException or Win32Exception or ArgumentException) { return false; }
        finally { _commands.Release(); }
    }
}