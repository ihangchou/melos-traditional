using AFMediaBar.Classes.Abstractions;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class ChineseOriginalLyricsTests
{
    [DataTestMethod]
    [DataRow("Romantic Cellphone","Jay Chou","November’s Chopin","浪漫手機")]
    [DataRow("Qi-Li-Xiang","Jay Chou","Common Jasmine Orange","七里香")]
    [DataRow("Won't Cry","Jay Chou & Ashin Chen","Greatest Works Of Art","說好不哭")]
    [DataRow("Chapter Seven","Jay Chou","Still Fantasy","夜的第七章")]
    public void SearchUsesTheVerifiedChineseRecordingName(string title,string artist,string album,string expected)
    {
        var request=new LyricsRequest(title,artist,album,229,null);
        var localized=ChineseOriginalLyricsPolicy.Localize(request);
        Assert.AreEqual(expected,localized.Title);
        Assert.AreEqual(229d,localized.DurationSeconds);
        Assert.IsTrue(localized.RequireChineseOriginal);
        Assert.AreEqual(title,request.Title);
        var other=request with { Album="Different Recording" };
        Assert.AreSame(other,ChineseOriginalLyricsPolicy.Localize(other));
    }
    private sealed class TestProvider(Func<LyricsRequest,LyricsResult?> read) : ILyricsProvider
    {
        public string SourceName => "LRCLIB";
        public Task<LyricsResult?> GetLyricsAsync(LyricsRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(read(request));
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ServiceChecksOriginalNameBeforeRetainingSafeDisplayNameFallback(bool aliasHasLyrics)
    {
        var calls=new List<string>();
        var request=new LyricsRequest("Romantic Cellphone","Jay Chou","November’s Chopin",229,null);
        var playable=LyricsTextParser.Parse("[00:06.00]今日再次相逢\n[00:08.00]明日仍可相見");
        var service=new LyricsService(new TestProvider(key =>
        {
            calls.Add(key.Title);
            return key.Title == "浪漫手機" && !aliasHasLyrics ? null : new("LRCLIB",playable,100);
        }));
        Assert.IsNotNull(await service.GetLyricsAsync(request,CancellationToken.None));
        if(aliasHasLyrics) CollectionAssert.AreEqual(new[]{"浪漫手機"},calls);
        else CollectionAssert.AreEqual(new[]{"浪漫手機","Romantic Cellphone"},calls);
    }

    [TestMethod]
    public async Task KnownChineseRecordingRejectsLatinOnlySearchHit()
    {
        var request=new LyricsRequest("Romantic Cellphone","Jay Chou","November’s Chopin",229,null);
        var mistaken=LyricsTextParser.Parse("[00:06.00]This is an unrelated song\n[00:08.00]Again tomorrow");
        var service=new LyricsService(new TestProvider(_ => new("LRCLIB",mistaken,100)));
        Assert.IsNull(await service.GetLyricsAsync(request,CancellationToken.None));
    }

}
