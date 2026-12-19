using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public class JapaneseOriginalLiveVerification
{
    [TestMethod]
    [TestCategory("External")]
    public async Task ActualCatalogueReturnsJapaneseOriginalsForTheTwoAppleMusicRecordings()
    {
        if(Environment.GetEnvironmentVariable("MELOS_VERIFY_JP_LIVE")!="1")Assert.Inconclusive("Explicit local network verification only.");
        var provider=new LrclibLyricsProvider();
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        async Task Check(string title,string album,double duration)
        {
            var request=JapaneseOriginalLyricsPolicy.Localize(new LyricsRequest(title,"YOASOBI",album,duration,null,SourceAppId:AppleMusicTimeline.SourceId));
            var result=await provider.GetLyricsAsync(request,cts.Token);
            Assert.IsNotNull(result,$"No verified Japanese recording for {title}");
            Assert.IsTrue(JapaneseOriginalLyricsPolicy.HasJapaneseLines(result.Document.Lines.Select(l=>l.Text)));
            var enriched=await LocalLyricRomanization.EnrichAsync(result,cts.Token);
            var candidates=enriched.Document.Lines.Where(l=>LocalizedLyricTypography.Detect(l.Text)=="ja").ToArray();
            Assert.IsTrue(candidates.Length>10);
            Assert.IsTrue(candidates.Any(l=>!string.IsNullOrWhiteSpace(l.Romanization)));
            Console.WriteLine($"{title}: {result.TimingKey}; {candidates.Length} Japanese lines; original preserved with supplemental readings");
        }
        await Task.WhenAll(Check("Idol","THE BOOK 3",211),Check("Monster","Monster - Single",205));
    }
}