using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using AFMediaBar.Classes.Models;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass, DoNotParallelize]
public sealed class NativeAppleMotionVerification
{
    [STATestMethod]
    public void CachedMotionRevealsFrameLoopsAndRestoresTheStaticJacket()
    {
        if (Environment.GetEnvironmentVariable("MELOS_NATIVE_MOTION") != "1" ||
            AppleMotionCoverPilot.ResolveLocalFile("lover") is null)
        {
            Assert.Inconclusive("Run on a Windows desktop with the cached Apple Music Lover cover.");
            return;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        MediaElement Player() => new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close,
            Opacity = 0, IsMuted = true, Volume = 0, ScrubbingEnabled = true };
        var front = Player(); var back = Player();
        var group = new Grid();
        group.Children.Add(front); group.Children.Add(back);
        var window = new Window { Width = 256, Height = 256, Left = -5000, Top = -5000,
            ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None, Content = group };
        bool ready = false, looped = false;
        using var controller = new MotionJacketPlayback(front, back, "native test", value => ready = value);
        var snapshot = MediaSnapshot.Disconnected with
        {
            SourceId = "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App", IsConnected = true, IsPlaying = true,
            Artist = "Taylor Swift", AppleAlbumArtist = "Taylor Swift", AppleAlbumTitle = "Lover", Title = "Lover"
        };
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
        var start = DateTime.UtcNow;
        timer.Tick += (_, _) =>
        {
            controller.Tick();
            looped |= ready && Panel.GetZIndex(back) > Panel.GetZIndex(front) && back.Opacity > .95 && front.Opacity == 0;
            if (looped || DateTime.UtcNow - start > TimeSpan.FromSeconds(27)) frame.Continue = false;
        };
        try
        {
            window.Show();
            controller.Sync(snapshot, true);
            timer.Start();
            Dispatcher.PushFrame(frame);
            Assert.IsTrue(ready, "The poster must stay visible until the decoder provides a frame.");
            Assert.IsTrue(looped, "The standby decoder should complete at least one crossfade.");
            controller.Sync(snapshot, false);
            Assert.IsFalse(ready);
            Assert.IsNull(front.Source);
            Assert.IsNull(back.Source);
        }
        finally { timer.Stop(); window.Close(); }
    }
}