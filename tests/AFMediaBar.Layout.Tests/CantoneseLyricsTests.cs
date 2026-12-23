using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Classes.Settings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class CantoneseLyricsTests
{
    private static LyricsRequest Track(string title,string artist,string album="") => new(title,artist,album,229,null);
    private static LyricDocument Doc(params string[] lines) => new(
        lines.Select((text,i)=>new LyricLine(i+1,i+2,text)
        {Words=[new(i+1,i+2,text)],Translation="Translation"}).ToArray(),LyricsSyncType.SyllableSynced,"test");

    [TestMethod]
    public void ExplicitTagsAreNotConfusedWithChineseCharacterRegions()
    {
        Assert.AreEqual("yue",CantoneseLyricsPolicy.ReadSourceLanguage("[la:yue-Hant-HK]\n[00:01.00]香港","LRC"));
        Assert.AreEqual("cmn",CantoneseLyricsPolicy.ReadSourceLanguage("[lang:cmn]\n[00:01.00]你好","LRC"));
        Assert.IsNull(CantoneseLyricsPolicy.ReadSourceLanguage("[language:zh-HK]\n[00:01.00]你好","LRC"));
        Assert.AreEqual("yue",CantoneseLyricsPolicy.ReadSourceLanguage(
            "<tt xml:lang=\"yue\" xmlns=\"http://www.w3.org/ns/ttml\"><body/></tt>","TTML"));
        Assert.IsNull(CantoneseLyricsPolicy.ReadSourceLanguage(
            "<tt xml:lang=\"zh-Hant\" xmlns=\"http://www.w3.org/ns/ttml\"><body/></tt>","TTML"));
    }

    [TestMethod]
    public void CantoneseAliasMatchesEditionAndDoesNotAssumeSinophoneArtistsAlwaysSingCantonese()
    {
        var known=Track("Unconditional","Eason Chan","Getting Ready");
        var alias=CantoneseLyricsPolicy.Localize(known);
        Assert.AreEqual("無條件",alias.Title);
        Assert.AreEqual("陳奕迅",alias.Artist);
        Assert.AreEqual(known.DurationSeconds,alias.DurationSeconds);
        var other=Track("Unconditional","Unknown Singer","Getting Ready");
        Assert.AreSame(other,CantoneseLyricsPolicy.Localize(other));
        Assert.AreEqual("yue",CantoneseLyricsPolicy.Mark(Doc("何時可以再見"),known).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(Doc("何時可以再見"),Track("十年","陳奕迅")).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(Doc("何時可以再見"),other).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(Doc("何時可以再見"),Track("別的歌","陳奕迅","Unknown")).PronunciationLanguage);
    }

    [DataTestMethod]
    [DataRow("最佳損友", "Eason Chan", "Life Continues")]
    [DataRow("低調", "陳奕迅", "Life Continues…")]
    [DataRow("粵語殘片", "Eason Chan", "What's Going On...? (2nd Edition)")]
    [DataRow("裙下之臣", "陳奕迅", "What’s Going On…? (2nd Edition)")]
    [DataRow("All about Love", "Eason Chan & eason and the duo band", "L.O.V.E.")]
    public void RecognizesVerifiedCantoneseEvenWhenLyricsUseFormalWrittenChinese(string title,string artist,string album)
    {
        Assert.AreEqual("yue",CantoneseLyricsPolicy.Mark(Doc("今日再次相逢","明日仍可相見"),Track(title,artist,album)).PronunciationLanguage);
    }

    [TestMethod]
    public void MixedLanguageReleasesAndExplicitMandarinAreNotLabelledByAssociation()
    {
        var d=Doc("今日再次相逢","明日仍可相見");
        Assert.IsNull(CantoneseLyricsPolicy.Mark(d,Track("煙味","陳奕迅","What's Going On...? (2nd Edition)")).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(d,Track("清空","陳奕迅","L.O.V.E.")).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(d,Track("低調 (國語版)","陳奕迅","Life Continues")).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(d,Track("最佳損友","Someone else","Life Continues")).PronunciationLanguage);
        var key=Track("All about Love","Eason Chan & eason and the duo band","L.O.V.E.");
        var alias=CantoneseLyricsPolicy.Localize(key);
        Assert.AreEqual("與你常在",alias.Title);
        Assert.AreEqual(key.DurationSeconds,alias.DurationSeconds);
        var other=key with { Album="Other album" };
        Assert.AreSame(other,CantoneseLyricsPolicy.Localize(other));
    }

    [DataTestMethod]
    [DataRow("夜機", "Priscilla Chan", "永遠是你的朋友", 1443008807L)]
    [DataRow("千千闋歌", "陳慧嫻", "永遠是你的陳慧嫻", 1543369133L)]
    [DataRow("海闊天空", "Beyond", "Rock’n’Roll", 79668657L)]
    [DataRow("囍帖街", "Kay Tse", "Binary", 1443655397L)]
    public void WrittenCantoneseRecognisesExactRecordingWithOrWithoutACatalogId(string title, string artist, string album, long id)
    {
        var text = Doc("風中盼望星光再現", "明月未曾離開");
        Assert.AreEqual("yue", CantoneseLyricsPolicy.Mark(text, Track(title, artist, album)).PronunciationLanguage);
        Assert.AreEqual("yue", CantoneseLyricsPolicy.Mark(text, Track("Localised name", "Artist", "Release") with
            { AppleCatalogTrackId = id }).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(text, Track(title, artist, "Unverified release")).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(text, Track(title, "Another singer", album)).PronunciationLanguage);
    }

    [TestMethod]
    public void SameMelodyAndCollectionDoNotOverrideMandarinRecording()
    {
        var written = Doc("昔日不再回來", "今日仍想相見");
        var compilation = "2013 陳奕迅 Music Life 精選";
        Assert.AreEqual("yue", CantoneseLyricsPolicy.Mark(written, Track("明年今日", "Eason Chan", compilation) with
            { AppleCatalogTrackId = 667921833 }).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(written, Track("十年", "Eason Chan", compilation) with
            { AppleCatalogTrackId = 667921994 }).PronunciationLanguage);
        Assert.AreEqual("cmn", CantoneseLyricsPolicy.Mark(written with { PronunciationLanguage = "yue" },
            Track("十年", "Eason Chan", compilation) with { AppleCatalogTrackId = 667921994 }).PronunciationLanguage);
    }

    [TestMethod]
    public void TwoDistinctStrongMarkersNeedTwoDifferentLines()
    {
        var track = Track("Unknown", "Unknown");
        Assert.AreEqual("yue", CantoneseLyricsPolicy.Mark(Doc("唔再等待", "我喺門外"), track).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(Doc("我唔喺門外", "風在門外"), track).PronunciationLanguage);
        Assert.IsNull(CantoneseLyricsPolicy.Mark(Doc("我尚未回來", "此刻還在等你"), track).PronunciationLanguage);
    }

    [TestMethod]
    public void JoinsTheSameSublineAsJapaneseOnlyWhenLanguageIsConfirmed()
    {
        var d=Doc("佢哋今日喺樓下","我唔想返嚟");
        var tagged=CantoneseLyricsPolicy.Mark(d,Track("Test","Unknown"));
        Assert.AreEqual("yue",tagged.PronunciationLanguage);
        Assert.AreEqual("yue",LocalizedLyricTypography.ScriptFor(tagged.Lines[0].Text,tagged));
        Assert.AreEqual("cmn",CantoneseLyricsPolicy.Mark(d with { PronunciationLanguage="cmn" },Track("Test","Unknown")).PronunciationLanguage);
        var sample=new LyricLine(5,6,"香港")
        {
            Romanization="hoeng1 gong2",Translation="Hong Kong",Words=[new(5,6,"香港")],HasExplicitEnd=true
        };
        LocalizedLyricTypography.RememberScript(sample,"yue");
        var shown=LyricLanguagePresentationPolicy.ResolveLine(sample,LyricsLanguageMode.Bilingual,multiline:true);
        Assert.AreEqual("香港",shown.PrimaryText);
        Assert.AreEqual("hoeng1 gong2\nHong Kong",shown.SecondaryText);
        Assert.AreSame(sample.Words,shown.TimingLine!.Words);
        Assert.AreEqual(string.Empty,LyricLanguagePresentationPolicy.ResolveLine(sample,LyricsLanguageMode.OriginalOnly).SecondaryText);
    }
}
