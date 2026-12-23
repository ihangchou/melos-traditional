using System.Windows;
using AFMediaBar.Classes.Settings;

namespace AFMediaBar.Views.Windows;

public partial class DesktopMusicCardWindow
{
    private MotionJacketPlayback? _motionJacket;
    private bool _motionOpened => WideMotionCoverLayers?.Tag is not null;

    internal static bool ShouldWarmMotionLoop(double secondsLeft) => MotionJacketPlayback.ShouldWarmMotionLoop(secondsLeft);
    internal static bool CanRevealMotionFrame(bool decoderOpened,double milliseconds) => MotionJacketPlayback.CanRevealMotionFrame(decoderOpened,milliseconds);
    internal static bool MotionNeedsStaticFallback(double milliseconds,bool holding,bool playing) => MotionJacketPlayback.MotionNeedsStaticFallback(milliseconds,holding,playing);
    internal static bool CanFetchMotionCover(bool playing,bool hasMedia,bool pending,bool retryDue) => MotionJacketPlayback.CanFetchMotionCover(playing,hasMedia,pending,retryDue);
    internal static string? PickMotionCoverKey(bool available,bool isAppleMusic,string? artist,string? album) => MotionJacketPlayback.PickMotionCoverKey(available,isAppleMusic,artist,album);
    internal static bool ShouldHoldOutgoingFrame(double secondsLeft) => MotionJacketPlayback.ShouldHoldOutgoingFrame(secondsLeft);

    private void SyncMotionCover()
    {
        if (WideMotionCover is null || WideMotionCoverNext is null || _isClosing) return;
        bool enabled = IsVisible && WindowState != WindowState.Minimized &&
            _activeStyle == DesktopCardStyle.FlagshipWidescreen && !_hideArtwork &&
            !SystemParameters.HighContrast && DesktopMotion.UseDecorativeEffects;
        if (!enabled && _motionJacket is null) return;
        _motionJacket ??= new MotionJacketPlayback(WideMotionCover, WideMotionCoverNext, "Widescreen", ready =>
        {
            WideMotionCoverLayers.Tag = ready ? "ready" : null;
            WideArtworkPlaceholder.Visibility = IsLandscape || _snapshot.Artwork is not null
                ? Visibility.Collapsed : Visibility.Visible;
            SyncDesktopArtworkContinuity();
        });
        _motionJacket.Sync(_snapshot, enabled);
    }

    private void TickMotionCover() => _motionJacket?.Tick();
    private void ResetMotionCover() { _motionJacket?.Dispose(); _motionJacket = null; }
}