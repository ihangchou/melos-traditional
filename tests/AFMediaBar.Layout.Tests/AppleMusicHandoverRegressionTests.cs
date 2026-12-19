using System.Text.Json;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
[DoNotParallelize]
public class AppleMusicHandoverRegressionTests
{
    [TestMethod]
    public async Task LiveAppleMusicLyricProviderProbe()
    {
        if (Environment.GetEnvironmentVariable("MELOS_LIVE_PROVIDER_PROBE") != "1")
            Assert.Inconclusive("Opt-in live lyric provider diagnostic.");
        var tracks = new[]
        {
            new LyricsRequest("Getaway Car", "Taylor Swift", "reputation", 233, NetEaseSongId: null, SourceAppId: AppleMusicTimeline.SourceId),
            new LyricsRequest("Zankyosanka","Aimer","Zankyosanka / Asa ga kuru - EP",184, NetEaseSongId: null, SourceAppId: AppleMusicTimeline.SourceId),
            new LyricsRequest("ELEVEN","IVE","ELEVEN - Single",178, NetEaseSongId: null, SourceAppId: AppleMusicTimeline.SourceId),
            new LyricsRequest("Show Me Love (feat. Miguel)", "Alicia Keys", "ALICIA (Bonus Tracks Edition)", 188, NetEaseSongId: null, SourceAppId: AppleMusicTimeline.SourceId),
            new LyricsRequest("Show Me Love", "Alicia Keys", "ALICIA", 188, NetEaseSongId: null, SourceAppId: AppleMusicTimeline.SourceId),
            new LyricsRequest("Show Me Love", "Alicia Keys & Miguel", "Show Me Love - Single", 188, NetEaseSongId: null, SourceAppId: AppleMusicTimeline.SourceId)
        };
        foreach (var track in tracks)
        {
            var providers = new AFMediaBar.Classes.Abstractions.ILyricsProvider[] {
                new QQMusicLyricsProvider(), new LrclibLyricsProvider(), new NetEaseSearchLyricsProvider(),
                new KugouLyricsProvider(), new SodaMusicLyricsProvider()
            };
            using var token = new CancellationTokenSource(TimeSpan.FromSeconds(16));
            var result = await new LyricsService(providers).GetLyricsAsync(track, token.Token);
            var translated = result is null ? 0 : AppleLyricTranslationMerge.CountChinese(result.Document);
            var bilingual = result?.Document.Lines.Count(l =>
                !string.IsNullOrWhiteSpace(LyricLanguagePresentationPolicy.ResolveLine(l,
                    AFMediaBar.Classes.Settings.LyricsLanguageMode.Bilingual, multiline: true).SecondaryText)) ?? 0;
            Console.WriteLine($"{track.Title}: {result?.Source ?? "unavailable"}, Chinese={translated}, bilingual rows={bilingual}");
            if (track.Title == "Zankyosanka" && result is not null)
            {
                var line = result.Document.Lines.OrderBy(l => Math.Abs(l.Start-157)).First();
                Console.WriteLine($"Target cue {line.Start:0.0}s: suppliedTranslation={line.Translation is not null}, backedByChinese={translated > 0}");
            }
            Assert.IsTrue(bilingual >= translated, "Bilingual presentation must preserve the fetched translations.");
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void EastAsianOriginalAndReadingCanKeepVerifiedChineseBelow(bool japanese)
    {
        var text = japanese ? new[]{"\u3042\u3055\u306e\u7a7a","\u3044\u3063\u3057\u3087\u306b\u884c\u304f","\u672c\u3092\u8aad\u307f\u307e\u3059","\u3053\u306e\u6b4c\u3092\u3046\u305f\u3046","\u661f\u3092\u307f\u308b"} :
            new[]{"\uc544\uce68\uc774\uc57c","\ud568\uaed8 \uac00\uc694","\ucc45\uc744 \uc77d\uc5b4","\ub178\ub798\ub97c \ubd88\ub7ec","\ubcc4\uc744 \ubcf8\ub2e4"};
        LyricDocument Doc(bool translated) => new(text.Select((s,i)=>new LyricLine(i*5,i*5+4,s) {
            Romanization = "reading",
            Translation = translated ? "\u540e\u6765" : null,
            Words = [new(i*5,i*5+2,s)]
        }).ToArray(),LyricsSyncType.SyllableSynced,"fixture");
        var original = Doc(false);
        var result = AppleLyricTranslationMerge.AddMissing(original,Doc(true));
        LocalizedLyricTypography.Annotate(result);
        Assert.AreEqual(5,AppleLyricTranslationMerge.CountChinese(result));
        Assert.AreSame(original.Lines[2].Words,result.Lines[2].Words);
        var settings = AFMediaBar.Classes.Settings.SettingsManager.Current;
        var previous = settings.TraditionalChineseTranslations;
        try
        {
            settings.TraditionalChineseTranslations = true;
            Assert.AreEqual("reading\n\u5f8c\u4f86",
                LyricLanguagePresentationPolicy.ResolveLine(result.Lines[2], AFMediaBar.Classes.Settings.LyricsLanguageMode.Bilingual,true).SecondaryText);
        }
        finally { settings.TraditionalChineseTranslations = previous; }
    }

    [TestMethod]
    public void JapaneseHistoricalGlyphsPreserveWordTimingAndRawLyrics()
    {
        var raw = new LyricLine(1,5,"\u5f8c\u6094\u3092\u97ff\u304b\u305b\u308b\u6b8b\u97ff"){
            Words = [new(1,2,"\u5f8c\u6094"),new(3,5,"\u6b8b\u97ff")],
            Romanization = "reading", Translation = "\u7e41\u9ad4"
        };
        var shown = LyricOriginalOrthography.Display(raw,true);
        Assert.AreEqual("\u5f8c\uFA3D",shown.Words[0].Text);
        Assert.AreEqual("\u6B98\uFA69",shown.Words[1].Text);
        Assert.AreEqual(raw.Words[1].Start,shown.Words[1].Start);
        Assert.AreEqual(raw.Words[1].End,shown.Words[1].End);
        Assert.AreEqual(raw.Romanization,shown.Romanization);
        Assert.AreEqual(raw.Translation,shown.Translation);
        Assert.AreEqual("\u6b8b\u97ff",raw.Words[1].Text);
    }

    private static LyricDocument Fixture(double shift = 0, bool translated = false, string textPrefix = "")
    {
        var text = new[] {"First small verse", "A second line", "Next in order", "Still one more", "This is the last"};
        return new(text.Select((line, i) => new LyricLine(i*5+shift, i*5+shift+4, textPrefix+line)
        {
            Words = [new(i*5+shift, i*5+shift+4, textPrefix+line)],
            Translation = translated ? "\u540e\u6765" : null
        }).ToArray(), LyricsSyncType.SyllableSynced, "test");
    }

    [TestMethod]
    public void RestoresChineseBeneathEnglishWithoutReplacingTiming()
    {
        var original = Fixture();
        var merged = AppleLyricTranslationMerge.AddMissing(original, Fixture(0.8, true));
        Assert.AreEqual(5, AppleLyricTranslationMerge.CountChinese(merged));
        Assert.AreEqual(original.Lines[2].Start, merged.Lines[2].Start);
        Assert.AreSame(original.Lines[2].Words, merged.Lines[2].Words);
        Assert.AreEqual("\u5f8c\u4f86", TraditionalLyricTranslation.Display(merged.Lines[2], true));
    }

    [TestMethod]
    public void RefusesOtherRecordingAndIdenticalTimelineWithDifferentLyrics()
    {
        var original = Fixture();
        Assert.AreSame(original, AppleLyricTranslationMerge.AddMissing(original, Fixture(10, true)));
        Assert.AreSame(original, AppleLyricTranslationMerge.AddMissing(original, Fixture(0, true, "different ")));
    }

    [TestMethod]
    public void TrackSearchStillRequiresExactReleaseAndRecording()
    {
        using var d = JsonDocument.Parse("""
        [{"collectionName":"Test (Deluxe)","artistName":"Artist","trackName":"Track","artworkUrl100":"https://is1-ssl.mzstatic.com/deluxe/100x100bb.jpg"},
         {"collectionName":"Test","artistName":"Artist","trackName":"Other","artworkUrl100":"https://is1-ssl.mzstatic.com/other/100x100bb.jpg"},
         {"collectionName":"Test","artistName":"Artist","trackName":"Track","artworkUrl100":"https://is1-ssl.mzstatic.com/exact/100x100bb.jpg"}]
        """);
        Assert.AreEqual("https://is1-ssl.mzstatic.com/exact/512x512bb.jpg",
            VerifiedAppleArtworkCache.SelectExactAlbum(d.RootElement,"Artist","Test","Track"));
        Assert.IsNull(VerifiedAppleArtworkCache.SelectExactAlbum(d.RootElement,"Artist","Test","Missing"));
    }
}