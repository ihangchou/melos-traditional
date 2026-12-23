using System.Windows;
using AFMediaBar.Classes.Settings;

namespace AFMediaBar.Views.Windows;

public partial class DesktopMusicCardWindow
{
    private async void WideAudioButton_Click(object sender, RoutedEventArgs e)
    {
        if (_audioInteractionService is null || !_snapshot.IsConnected) return;
        WideAudioReadout.Text = "…";
        WideAudioPopup.IsOpen = true;
        var source = _snapshot.SourceId;
        try
        {
            var volume = await Task.Run(_audioInteractionService.GetCurrentMediaVolume);
            if (!_isClosing && WideAudioPopup.IsOpen && _snapshot.SourceId == source)
                WideAudioReadout.Text = volume is null ? "—" : $"{volume.VolumePercent}%";
        }
        catch { if (WideAudioPopup.IsOpen) WideAudioReadout.Text = "—"; }
    }

    private async void WideAudioDown_Click(object sender, RoutedEventArgs e) => await AdjustWideAudioAsync(-1);
    private async void WideAudioUp_Click(object sender, RoutedEventArgs e) => await AdjustWideAudioAsync(1);

    private async Task AdjustWideAudioAsync(int steps)
    {
        if (_audioInteractionService is null || !_snapshot.IsConnected || _isAutoSecondarySession || _isClosing) return;
        try
        {
            var result = await _audioInteractionService.AdjustCurrentMediaVolumeDetailedAsync(steps);
            if (!_isClosing && WideAudioPopup.IsOpen)
                WideAudioReadout.Text = result.VolumePercent is int value ? $"{value}%" : "—";
        }
        catch { if (WideAudioPopup.IsOpen) WideAudioReadout.Text = "—"; }
    }
}