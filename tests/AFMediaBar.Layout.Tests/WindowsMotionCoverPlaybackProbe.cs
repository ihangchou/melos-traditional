using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class WindowsMotionCoverPlaybackProbe
{
    [STATestMethod]
    public void PlaysAndPausesBothOfficialCoverFilesThroughTheWindowsDecoder()
    {
        var dir=Environment.GetEnvironmentVariable("MELOS_MOTION_FIXTURE_DIR");
        if (string.IsNullOrEmpty(dir)) Assert.Inconclusive("Local opt-in playback verification.");
        foreach(var asset in new[]{"lover.mp4","showgirl.mp4"})
        {
            var player=new MediaPlayer { IsMuted=true, Volume=0 };
            bool ready=false;
            Exception? error=null;
            player.MediaOpened+=(_,_)=>ready=true;
            player.MediaFailed+=(_,e)=>error=e.ErrorException;
            void Pump(int ms)
            {
                var sw=Stopwatch.StartNew();
                while(sw.ElapsedMilliseconds<ms && error is null) {
                    Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.Background);
                    Thread.Sleep(15);
                }
            }
            try
            {
                player.Open(new Uri(Path.Combine(dir!,asset)));
                player.Play();
                var deadline=DateTime.UtcNow.AddSeconds(7);
                while(!ready && error is null && DateTime.UtcNow<deadline) Pump(80);
                Assert.IsTrue(ready && player.HasVideo, $"{asset}: {error}");
                Assert.AreEqual(768,player.NaturalVideoWidth,asset);
                Assert.AreEqual(768,player.NaturalVideoHeight,asset);
                var start=player.Position.TotalSeconds; Pump(620);
                Assert.IsTrue(player.Position.TotalSeconds-start>.2,asset);
                player.Pause(); Pump(160);
                var held=player.Position.TotalSeconds; Pump(300);
                Assert.AreEqual(held,player.Position.TotalSeconds,.12,asset);
                Assert.IsNull(error);
                Console.WriteLine($"{asset}: Windows decoder 768 x 768; advanced and paused.");
            }
            finally{player.Close();}
        }
    }
}