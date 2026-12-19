using System.Net;
using System.Net.Http;
using System.Text.Json;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class UnisonLyricsProviderTests
{
    private static readonly LyricsRequest Track = new("Song", "Artist", "Album", 180, null);
    private const string Lrc = "[00:04.00]First fixture line\n[00:07.00]Second fixture line";
    private const string Ttml = """
        <tt xmlns="http://www.w3.org/ns/ttml" xml:lang="en"><body><div>
        <p begin="4s" end="6s"><span begin="4s" end="4.7s">Hello </span><span begin="4.7s" end="5.8s">world</span></p>
        <p begin="7s" end="9s"><span begin="7s" end="7.7s">Next </span><span begin="7.7s" end="8.8s">line</span></p>
        </div></body></tt>
        """;
    private static object Entry(string song = "Song", string album = "Album", string format = "lrc", string sync = "linesync",
        string raw = Lrc, double duration = 180, int id = 123) => new
    {
        id, videoId = "abcdefghijk", isrc = "USXXX2600001", song, artist = "Artist", album, duration,
        format, syncType = sync, lyrics = raw,
        submitter = new { keyId = new string('f', 64), displayName = "A curator" }
    };

    [TestMethod]
    public void ParsesLineTimestampsAndCreditsWithoutInventingWordTiming()
    {
        var result = UnisonLyricsProvider.Parse(Track, JsonSerializer.SerializeToElement(Entry()), 180);
        Assert.IsNotNull(result);
        Assert.AreEqual(LyricsSyncType.LineSynced, result.Document.SyncType);
        Assert.AreEqual(4d, result.Document.Lines[0].Start);
        Assert.AreEqual(0, result.Document.Lines[0].Words.Count);
        Assert.AreEqual("A curator", result.Attribution?.Contributor);
        Assert.AreEqual("https://unison.betterlyrics.org/song/abcdefghijk", result.Attribution?.SourceLink.AbsoluteUri);
        Assert.AreEqual("Unison:123", result.TimingKey);
    }

    [TestMethod]
    public void ParsesTtmlWordTimings()
    {
        var result = UnisonLyricsProvider.Parse(Track, JsonSerializer.SerializeToElement(
            Entry(format: "ttml", sync: "richsync", raw: Ttml)), 180);
        Assert.IsNotNull(result);
        Assert.AreEqual(2, result.Document.Lines[0].Words.Count);
        Assert.AreEqual(4.7, result.Document.Lines[0].Words[1].Start, 0.001);
    }

    [TestMethod]
    public void RejectsPlainTextWrongEditionsAndExternalXml()
    {
        Assert.IsNull(UnisonLyricsProvider.Parse(Track, JsonSerializer.SerializeToElement(Entry(format: "plain", sync: "plain")), 180));
        Assert.IsNull(UnisonLyricsProvider.Parse(Track, JsonSerializer.SerializeToElement(Entry(song: "Song - Live")), 180));
        Assert.IsNull(UnisonLyricsProvider.Parse(Track, JsonSerializer.SerializeToElement(Entry(album: "Album Deluxe")), 180));
        Assert.IsNull(UnisonLyricsProvider.Parse(Track, JsonSerializer.SerializeToElement(Entry()), 183));
        Assert.IsNull(UnisonLyricsProvider.Parse(Track, JsonSerializer.SerializeToElement(
            Entry(format: "ttml", sync: "richsync", raw: "<!DOCTYPE tt [<!ENTITY external SYSTEM 'https://example.invalid/no'>]>" + Ttml)), 180));
    }

    [TestMethod]
    public async Task OnlyRequestsLyricsForMatchedCandidateAndPassesItThroughFallbackService()
    {
        using var handler = new FakeHttp();
        using var client = new HttpClient(handler);
        var unison = new UnisonLyricsProvider(client);
        var result = await new LyricsService(unison).GetLyricsAsync(
            Track with { SourceAppId = "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App" }, CancellationToken.None);
        Assert.IsNotNull(result);
        Assert.AreEqual("Unison", result.Source);
        CollectionAssert.AreEqual(new[] { "/lyrics/search", "/lyrics/123" }, handler.Paths.ToArray());
    }

    [TestMethod]
    public async Task ExistingTimedResultPreventsRequestToUnison()
    {
        using var handler = new FakeHttp();
        using var client = new HttpClient(handler);
        var primary = new FixedLyrics("QQMusic", new LyricsResult("QQMusic", LyricsTextParser.Parse(Lrc), 85));
        var result = await new LyricsService(primary, new UnisonLyricsProvider(client))
            .GetLyricsAsync(Track with { SourceAppId = "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App" }, CancellationToken.None);
        Assert.AreEqual("QQMusic", result?.Source);
        Assert.AreEqual(0, handler.Paths.Count);
    }

    [TestMethod]
    public async Task ExistingSourceMissUsesUnisonButNonApplePlaybackDoesNot()
    {
        using var handler = new FakeHttp();
        using var client = new HttpClient(handler);
        var service = new LyricsService(new FixedLyrics("QQMusic", null), new UnisonLyricsProvider(client));
        Assert.IsNull(await service.GetLyricsAsync(Track with { SourceAppId = "Spotify" }, CancellationToken.None));
        Assert.AreEqual(0, handler.Paths.Count);
        var result = await service.GetLyricsAsync(Track with { SourceAppId = "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App" }, CancellationToken.None);
        Assert.AreEqual("Unison", result?.Source);
        Assert.AreEqual(2, handler.Paths.Count);
    }

    private sealed class FixedLyrics(string id, LyricsResult? result) : AFMediaBar.Classes.Abstractions.ILyricsProvider
    {
        public string SourceName => id;
        public Task<LyricsResult?> GetLyricsAsync(LyricsRequest request, CancellationToken cancellationToken) => Task.FromResult(result);
    }

    [TestMethod]
    public async Task PublicCatalogSmokeForVerifiedLemonSingle()
    {
        if (Environment.GetEnvironmentVariable("MELOS_UNISON_LIVE_TEST") != "1")
        {
            Assert.Inconclusive("Network check is opt-in.");
            return;
        }
        var track = new LyricsRequest("Lemon", "Kenshi Yonezu", "Lemon - Single", 256, null);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var result = await new UnisonLyricsProvider().GetLyricsAsync(track, timeout.Token);
        Assert.IsNotNull(result);
        Assert.IsTrue(result.Document.Lines.Any(line => line.Words.Count > 1));
        Assert.IsNotNull(result.Attribution);
        Console.WriteLine($"Unison public smoke: {result.Document.SyncType}, {result.Document.Lines.Count} lines, {result.Document.Lines.Count(line => line.Words.Count > 1)} word-timed lines");
    }

    private sealed class FakeHttp : HttpMessageHandler
    {
        internal List<string> Paths { get; } = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var path = request.RequestUri!.AbsolutePath;
            Paths.Add(path);
            var data = path == "/lyrics/search"
                ? new[] { Entry(id: 1, song: "Song (Live)"), Entry(id: 2, duration: 198), Entry() }
                : Entry();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { success = true, data }))
            });
        }
    }
}
