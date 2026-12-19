using System.Text.Json;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class AppleMotionCatalogTests
{
    [TestMethod]
    public void MatchesOtherArtistsByExactEditionAndRejectsAmbiguousMatches()
    {
        const string json="""
        [
        {"artistName":"An Artist","collectionName":"Some Album (Deluxe)","trackName":"Same Song","collectionId":202},
        {"artistName":"Other Artist","collectionName":"Some Album","trackName":"Same Song","collectionId":303},
        {"artistName":"An Artist","collectionName":"Some Album","trackName":"Same Song","collectionId":101}
        ]
        """;
        using var doc=JsonDocument.Parse(json);
        Assert.AreEqual((101L,false),AppleMotionCatalog.SelectRelease(doc.RootElement,"An Artist","Some Album","Same Song"));
        Assert.AreEqual((202L,false),AppleMotionCatalog.SelectRelease(doc.RootElement,"An Artist","Some Album (Deluxe)",null));
        Assert.AreEqual((0L,false),AppleMotionCatalog.SelectRelease(doc.RootElement,"An Artist","Some Album","Wrong Song"));
        using var dup=JsonDocument.Parse(json[..json.LastIndexOf(']')] +
            ",{\"artistName\":\"An Artist\",\"collectionName\":\"Some Album\",\"trackName\":\"Same Song\",\"collectionId\":404}]");
        Assert.AreEqual((0L,true),AppleMotionCatalog.SelectRelease(dup.RootElement,"An Artist","Some Album","Same Song"));
        Assert.AreEqual(64,AppleMotionCatalog.KeyFor("An Artist","Some Album")!.Length);
    }

    [TestMethod]
    public void ReadsOnlyAlbumMotionAndUsesTheSameOfficialVideoFromAnUnprotectedPlaylist()
    {
        const string u="https://mvod.itunes.apple.com/test/cover.m3u8";
        var page="{\"videoArtwork\":{\"dictionary\":{\"motionDetailSquare\":{\"previewFrame\":{},\"video\":\""+u+"\"}},\"cropStyle\":\"cc\"}}";
        Assert.AreEqual(u,AppleMotionCatalog.ReadAlbumArtwork(page)!.AbsoluteUri);
        Assert.IsNull(AppleMotionCatalog.ReadAlbumArtwork(page.Replace(",\"video\":\""+u+"\"","")+",{\"trailer\":{\"video\":\""+u+"\"}}"));
        Assert.IsNull(AppleMotionCatalog.ReadAlbumArtwork(page.Replace("mvod.itunes.apple.com","example.com")));
        var tall=page.Replace("videoArtwork","tallVideoArtwork").Replace("motionDetailSquare","motionDetailTall");
        Assert.AreEqual(u,AppleMotionCatalog.ReadAlbumArtwork(tall)!.AbsoluteUri);
        var root=new Uri(u);
        string master="#EXTM3U\n#EXT-X-STREAM-INF:RESOLUTION=480x480,CODECS=\"avc1\"\n480.m3u8\n"+
            "#EXT-X-STREAM-INF:RESOLUTION=768x768,CODECS=\"avc1\"\n768.m3u8\n"+
            "#EXT-X-STREAM-INF:RESOLUTION=1080x1080,CODECS=\"hvc1\"\n1080.m3u8";
        Assert.AreEqual("https://mvod.itunes.apple.com/test/768.m3u8",AppleMotionCatalog.PickVariant(master,root)!.AbsoluteUri);
        string playlist="#EXTM3U\n#EXT-X-MAP:URI=\"cover.mp4\",BYTERANGE=\"890@0\"\n#EXTINF:4\n#EXT-X-BYTERANGE:8192@890\ncover.mp4\n#EXT-X-ENDLIST\n";
        Assert.AreEqual("https://mvod.itunes.apple.com/test/cover.mp4",AppleMotionCatalog.ReadSharedMp4(playlist,root)!.AbsoluteUri);
        Assert.IsNull(AppleMotionCatalog.ReadSharedMp4(playlist.Replace("#EXTINF:4","#EXT-X-KEY:METHOD=SAMPLE-AES\n#EXTINF:4"),root));
    }
    [TestMethod]
    public void StartsTheStandbyDecoderWhileTheOldFrameStillHasTime()
    {
        Assert.IsFalse(DesktopMusicCardWindow.ShouldWarmMotionLoop(1.2));
        Assert.IsTrue(DesktopMusicCardWindow.ShouldWarmMotionLoop(.65));
        Assert.IsTrue(DesktopMusicCardWindow.ShouldWarmMotionLoop(.21));
        Assert.IsFalse(DesktopMusicCardWindow.ShouldWarmMotionLoop(double.NaN));
    }

    [TestMethod]
    public void StartsOnlyWhilePlayingAndDoesNotDuplicateInFlightRequests()
    {
        Assert.IsFalse(DesktopMusicCardWindow.CanFetchMotionCover(false,false,false,true));
        Assert.IsFalse(DesktopMusicCardWindow.CanFetchMotionCover(true,true,false,true));
        Assert.IsFalse(DesktopMusicCardWindow.CanFetchMotionCover(true,false,true,true));
        Assert.IsFalse(DesktopMusicCardWindow.CanFetchMotionCover(true,false,false,false));
        Assert.IsTrue(DesktopMusicCardWindow.CanFetchMotionCover(true,false,false,true));
    }

    [TestMethod]
    public async Task DiscoversUncachedOtherAlbumOnDemandRetriesAndReusesTheLocalFile()
    {
        var folder=Path.Combine(Path.GetTempPath(),"MelosMotion-"+Guid.NewGuid());
        using var handler=new CatalogFixture();
        using var http=new System.Net.Http.HttpClient(handler);
        const string artist="An Artist", album="New Record", song="Current Track";
        var key=AppleMotionCatalog.KeyFor(artist,album)!;
        try
        {
            Assert.IsFalse(Directory.Exists(folder));
            var path=await AppleMotionCatalog.FindAndCacheAsync(key,artist,album,song,http,folder,"US",CancellationToken.None);
            Assert.IsNotNull(path);
            Assert.IsTrue(File.Exists(path));
            Assert.AreEqual(2,handler.SearchAttempts);
            Assert.AreEqual(1,handler.VideoRequests);
            Assert.AreEqual(1,Directory.GetFiles(folder).Length);
            int requests=handler.Total;
            Assert.AreEqual(path,await AppleMotionCatalog.FindAndCacheAsync(key,artist,album,song,http,folder,"US",CancellationToken.None));
            Assert.AreEqual(requests,handler.Total);
        }
        finally{if(Directory.Exists(folder)){foreach(var f in Directory.GetFiles(folder))File.Delete(f);Directory.Delete(folder);}}
    }

    [TestMethod]
    public void EvictsOldestManagedCoverWithoutRemovingUnknownFilesOrTrialCovers()
    {
        var folder=Directory.CreateTempSubdirectory("MelosMotionLimit-").FullName;
        try
        {
            var older=Path.Combine(folder,new string('a',64)+".mp4");
            var newer=Path.Combine(folder,new string('b',64)+".mp4");
            var pilot=Path.Combine(folder,"lover.mp4");
            var unknown=Path.Combine(folder,"personal.mp4");
            foreach(string file in new[]{older,newer,pilot,unknown})File.WriteAllBytes(file,new byte[10]);
            File.SetLastWriteTimeUtc(older,DateTime.UtcNow.AddHours(-2));
            File.SetLastWriteTimeUtc(newer,DateTime.UtcNow.AddHours(-1));
            Assert.IsTrue(AppleMotionCatalog.MakeCacheRoom(folder,10,30));
            Assert.IsFalse(File.Exists(older));
            Assert.IsTrue(File.Exists(newer));
            Assert.IsTrue(File.Exists(pilot));
            Assert.IsTrue(File.Exists(unknown));
        }
        finally { foreach(var f in Directory.GetFiles(folder))File.Delete(f);Directory.Delete(folder); }
    }

    private sealed class CatalogFixture : System.Net.Http.HttpMessageHandler
    {
        public int SearchAttempts, VideoRequests, Total;
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,CancellationToken token)
        {
            var u=request.RequestUri!;
            Total++;
            var response=new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK);
            if(u.Host=="itunes.apple.com")
            {
                if(++SearchAttempts==1)throw new System.Net.Http.HttpRequestException("Transient fixture EOF");
                response.Content=new System.Net.Http.StringContent("""
                {"results":[{"artistName":"An Artist","collectionName":"New Record","trackName":"Current Track","collectionId":12345}]}
                """);
            }
            else if(u.AbsolutePath=="/us/album/12345")
            {
                response.StatusCode=System.Net.HttpStatusCode.Found;
                response.Headers.Location=new Uri("/us/album/new-record/12345",UriKind.Relative);
            }
            else if(u.Host=="music.apple.com")response.Content=new System.Net.Http.StringContent("""
                {"videoArtwork":{"dictionary":{"motionDetailSquare":{"previewFrame":{},"video":"https://mvod.itunes.apple.com/cover.m3u8"}}}}
                """);
            else if(u.AbsolutePath=="/cover.m3u8")response.Content=new System.Net.Http.StringContent(
                "#EXTM3U\n#EXT-X-MAP:URI=\"cover.mp4\",BYTERANGE=\"890@0\"\n#EXTINF:4\n#EXT-X-BYTERANGE:8192@890\ncover.mp4\n#EXT-X-ENDLIST\n");
            else
            {
                VideoRequests++;
                var payload=new byte[4096];
                "ftyp"u8.CopyTo(payload.AsSpan(4));
                response.Content=new System.Net.Http.ByteArrayContent(payload);
            }
            return Task.FromResult(response);
        }
    }

    [TestMethod]
    public void AlbumMetadataAloneIsEnoughAndOnlyForEligibleApplePlayback()
    {
        Assert.AreEqual("lover",DesktopMusicCardWindow.PickMotionCoverKey(true,true,"Taylor Swift","Lover"));
        Assert.AreEqual(64,DesktopMusicCardWindow.PickMotionCoverKey(true,true,"Another Artist","Another Album")!.Length);
        Assert.IsNull(DesktopMusicCardWindow.PickMotionCoverKey(true,false,"Taylor Swift","Lover"));
        Assert.IsNull(DesktopMusicCardWindow.PickMotionCoverKey(false,true,"Taylor Swift","Lover"));
        Assert.IsNull(DesktopMusicCardWindow.PickMotionCoverKey(true,true,"Taylor Swift",null));
    }

    [TestMethod]
    public void MotionWaitsForDecoderProgressAndParksBeforeTheLoopBoundary()
    {
        Assert.IsFalse(DesktopMusicCardWindow.CanRevealMotionFrame(false,200));
        Assert.IsFalse(DesktopMusicCardWindow.CanRevealMotionFrame(true,0));
        Assert.IsFalse(DesktopMusicCardWindow.CanRevealMotionFrame(true,90));
        Assert.IsTrue(DesktopMusicCardWindow.CanRevealMotionFrame(true,100));
        Assert.IsFalse(DesktopMusicCardWindow.CanRevealMotionFrame(true,double.PositiveInfinity));
        Assert.IsFalse(DesktopMusicCardWindow.ShouldHoldOutgoingFrame(.5));
        Assert.IsTrue(DesktopMusicCardWindow.ShouldHoldOutgoingFrame(.35));
        Assert.IsTrue(DesktopMusicCardWindow.ShouldHoldOutgoingFrame(.15));
        Assert.IsFalse(DesktopMusicCardWindow.ShouldHoldOutgoingFrame(-1));
    }

    [TestMethod]
    public void KeepsStillCoverWhenADecoderStopsOrItsStandbyDoesNotBecomeReady()
    {
        Assert.IsFalse(DesktopMusicCardWindow.MotionNeedsStaticFallback(400,true,true));
        Assert.IsTrue(DesktopMusicCardWindow.MotionNeedsStaticFallback(710,true,true));
        Assert.IsFalse(DesktopMusicCardWindow.MotionNeedsStaticFallback(710,false,true));
        Assert.IsTrue(DesktopMusicCardWindow.MotionNeedsStaticFallback(1060,false,true));
        Assert.IsFalse(DesktopMusicCardWindow.MotionNeedsStaticFallback(5000,false,false));
        Assert.IsFalse(DesktopMusicCardWindow.MotionNeedsStaticFallback(double.NaN,false,true));
    }
}