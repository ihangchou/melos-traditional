using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class ChineseTitlePriorityTests
{
    private static LyricsRequest Track(string title="Horizon") => new(title,"Test Artist","Test Release",203,null,
        SourceAppId:"AppleInc.AppleMusicWin_nzyj5cx40ttqa!App");
    [TestMethod]
    public async Task IdentifiedCantoneseRecordingIsKeptEvenWithoutChineseStorefrontResult()
    {
        var request = new LyricsRequest("Night Flight", "Priscilla Chan", "Album", 203.1, null,
            SourceAppId: "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App");
        var returnedTrack = new AppleChineseTitleLookup.Song(1443008807, 20, 30, 203100,
            "Night Flight", "Priscilla Chan", "Album", "Cantopop");
        var resolved = await AppleChineseTitleLookup.FindAsync(request, (uri, _) =>
            Task.FromResult<IReadOnlyList<AppleChineseTitleLookup.Song>>(
                uri.AbsolutePath == "/search" ? [returnedTrack] : []), CancellationToken.None);

        Assert.IsNotNull(resolved);
        Assert.AreEqual(request.Title, resolved.Title);
        Assert.AreEqual(1443008807L, resolved.AppleCatalogTrackId);
        Assert.IsFalse(resolved.RequireChineseOriginal);
    }

    private static AppleChineseTitleLookup.Song Original => new(15,22,36,203100,"Horizon","Test Artist","Test Release","Mandopop");
    private static AppleChineseTitleLookup.Song Localized => new(15,22,36,203091,"遠方之歌","測試歌手","測試專輯","華語流行");

    [DataTestMethod]
    [DataRow("Horizon (遠方之歌)","遠方之歌")]
    [DataRow("遠方之歌（Horizon）","遠方之歌")]
    [DataRow("遠方之歌","遠方之歌")]
    [DataRow("Horizon (粵語版)","Horizon (粵語版)")]
    [DataRow("遠方之歌 (Acoustic)","遠方之歌 (Acoustic)")]
    [DataRow("Horizon (夜の歌)","Horizon (夜の歌)")]
    [DataRow("中文與A","中文與A")]
    public void MetadataChineseTitleHasPriorityWithoutStrippingVersionLabels(string original,string preferred)
    {
        Assert.AreEqual(preferred,ChineseOriginalLyricsPolicy.PreferExplicitChineseTitle(Track(original)).Title);
    }

    [DataTestMethod]
    [DataRow("Christmas Star (feat. Gary Yang)","Jay Chou","Children of the Sun","聖誕星")]
    [DataRow("Sicily","Jay Chou","Children of the Sun","西西里")]
    [DataRow("The Day It Rained","Jay Chou","Children of the Sun","那天下雨了")]
    [DataRow("Country Road","Jay Chou","Children of the Sun","鄉間的路")]
    public void LabelBilingualReleaseTitlesShareSearchPath(string title,string artist,string album,string expected)
    {
        var request=new LyricsRequest(title,artist,album,181,null);
        var localized=ChineseOriginalLyricsPolicy.Localize(request);
        Assert.AreEqual(expected,localized.Title);
        Assert.IsTrue(localized.RequireChineseOriginal);
        Assert.AreEqual(request.Title,title);
    }

    [TestMethod]
    public void UsesCantoneseNameOnlyForOriginalShallWeTalkRecording()
    {
        var key = new LyricsRequest("Shall We Talk","Eason Chan","Shall We Dance? Shall We Talk!",227,null);
        Assert.AreEqual("陪我講",CantoneseLyricsPolicy.Localize(key).Title);
        var altern=key with {Album="反正是我"};
        Assert.AreSame(altern,CantoneseLyricsPolicy.Localize(altern));
    }

    [TestMethod]
    public async Task UnknownRecordingUsesCatalogChineseNameWithMatchingPermanentIds()
    {
        var track=Track();
        var requests=new System.Collections.Concurrent.ConcurrentQueue<Uri>();
        var result=await AppleChineseTitleLookup.FindAsync(track,(uri,_)=>{
            requests.Enqueue(uri);
            IReadOnlyList<AppleChineseTitleLookup.Song> hits=uri.AbsolutePath=="/search" ? [Original] :
                uri.Query.Contains("country=tw",StringComparison.Ordinal) ? [Localized] : [];
            return Task.FromResult(hits);
        },CancellationToken.None);
        Assert.IsNotNull(result);
        Assert.AreEqual("遠方之歌",result.Title);
        Assert.AreEqual("Horizon",track.Title);
        Assert.IsTrue(result.RequireChineseOriginal);
        Assert.IsTrue(requests.All(u=>u.Host=="itunes.apple.com"));
        Assert.IsTrue(requests.Any(u=>u.Query.Contains("id=15",StringComparison.Ordinal)));
    }

    [TestMethod]
    public void RefusesWrongReleaseWrongDurationOrAmbiguousIdentity()
    {
        var key=Track();
        Assert.IsNull(AppleChineseTitleLookup.Identify(key,[Original with {Genre="Pop"}]));
        Assert.IsNull(AppleChineseTitleLookup.Identify(key,[Original,Original with {Id=16}]));
        Assert.IsNull(AppleChineseTitleLookup.Identify(key,[Original with {Title="Horizon (Live)"}]));
        Assert.IsNull(AppleChineseTitleLookup.LocalizedRecording(key,Original,[Localized with {DurationMs=215000}]));
        Assert.IsNull(AppleChineseTitleLookup.LocalizedRecording(key,Original,[Localized with {Id=16}]));
        Assert.IsNull(AppleChineseTitleLookup.LocalizedRecording(key,Original,[Localized with {AlbumId=58}]));
        Assert.IsNull(AppleChineseTitleLookup.LocalizedRecording(key,Original,[Localized with {ArtistId=59}]));
        Assert.IsFalse(AppleChineseTitleLookup.MayLookup(key with {SourceAppId="Spotify"}));
        Assert.IsFalse(AppleChineseTitleLookup.MayLookup(key with {Title="中文曲名"}));
    }
}