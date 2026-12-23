using System.Windows;

namespace AFMediaBar.Views.Windows;

public partial class TaskbarFullPanelWindow
{
    private MotionJacketPlayback? _panelMotionJacket;
    private bool _panelMotionReady;

    private void SyncPanelMotionCover()
    {
        if (PanelMotionCover is null || PanelMotionCoverNext is null) return;
        bool enabled = !_isClosing && IsVisible && !_displaySuspended && WindowState != WindowState.Minimized &&
            _fullBleedReadingCover && MediaInfoSection.IsVisible && !SystemParameters.HighContrast &&
            ResolvePanelMotion().UseTransitions && PanelMotionStrength > 0;
        if (!enabled && _panelMotionJacket is null) return;
        _panelMotionJacket ??= new MotionJacketPlayback(PanelMotionCover, PanelMotionCoverNext, "taskbar panel", ready =>
        {
            _panelMotionReady = ready;
            SyncArtworkContinuity();
        });
        _panelMotionJacket.Sync(_snapshot, enabled);
    }
}