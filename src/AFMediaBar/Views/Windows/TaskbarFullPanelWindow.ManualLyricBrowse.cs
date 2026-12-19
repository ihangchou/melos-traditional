using System.Windows.Input;
using System.Windows.Threading;
using AFMediaBar.Classes.Services;
namespace AFMediaBar.Views.Windows;
public partial class TaskbarFullPanelWindow
{
    private void LyricTheaterRoot_PreviewMouseWheel(object sender,MouseWheelEventArgs e)
    {
        if(_isClosing || !PanelPreferences.LyricsVisible || _snapshot.Lyrics?.Document is not {} doc)return;
        var now=DateTimeOffset.UtcNow;
        int steps=_manualLyricBrowse.WheelSteps(doc,e.Delta,now);
        e.Handled=true;
        if(!_manualLyricBrowse.Move(doc,ResolvePanelLyricPosition(now),steps,now)){ArmManualBrowseReturn();return;}
        if(_manualBrowseTimer is null)
        {
            _manualBrowseTimer=new DispatcherTimer();
            _manualBrowseTimer.Tick+=ManualBrowseIdleTick;
        }
        ArmManualBrowseReturn();
        UpdateLyrics();
    }
    private void ArmManualBrowseReturn()
    {
        if(_manualBrowseTimer is null)return;
        _manualBrowseTimer.Stop();
        var remaining=_manualLyricBrowse.Remaining(_snapshot.Lyrics?.Document,DateTimeOffset.UtcNow);
        if(remaining<=TimeSpan.Zero)return;
        _manualBrowseTimer.Interval=remaining+TimeSpan.FromMilliseconds(15);
        _manualBrowseTimer.Start();
    }
    private void ManualBrowseIdleTick(object? sender,EventArgs e)
    {
        _manualBrowseTimer?.Stop();
        if(_isClosing||!PanelPreferences.LyricsVisible){ResetManualLyricBrowse();return;}
        if(_manualLyricBrowse.Remaining(_snapshot.Lyrics?.Document,DateTimeOffset.UtcNow)>TimeSpan.Zero)
        {
            // A new wheel action can supersede a queued timer callback.
            ArmManualBrowseReturn();return;
        }
        // Use the same update path even if paused and the ordinary playback timer
        // is idle. Do not reset before the renderer consumes the expiry signal.
        UpdateLyrics();
    }
    private void ResetManualLyricBrowse()
    {
        _manualBrowseTimer?.Stop();_manualLyricBrowse.Reset();

    }
}