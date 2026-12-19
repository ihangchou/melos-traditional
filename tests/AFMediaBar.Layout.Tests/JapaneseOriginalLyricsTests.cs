using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using Lyricify.Lyrics.Providers.Web.LRCLIB;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public class JapaneseOriginalLyricsTests
{
    static LyricsRequest Req(string title,string album,double duration)=>new(title,"YOASOBI",album,duration,null);
    [TestMethod]
    public void LocalizedAppleMusicTitlesQueryActualJapaneseRelease()
    {
        var idol=JapaneseOriginalLyricsPolicy.Localize(Req("Idol","THE BOOK 3",211));
        var monster=JapaneseOriginalLyricsPolicy.Localize(Req("Monster","Monster - Single",205));
        Assert.AreEqual("アイドル",idol.Title);Assert.AreEqual("THE BOOK 3",idol.Album);Assert.IsTrue(idol.RequireJapaneseOriginal);
        Assert.AreEqual("怪物",monster.Title);Assert.AreEqual("怪物 - Single",monster.Album);Assert.IsTrue(monster.RequireJapaneseOriginal);
        Assert.IsFalse(JapaneseOriginalLyricsPolicy.Localize(Req("Monster (English Version)","E-SIDE",205)).RequireJapaneseOriginal);
        Assert.IsFalse(JapaneseOriginalLyricsPolicy.Localize(Req("Idol","E-SIDE 3",211)).RequireJapaneseOriginal);
    }
    [TestMethod]
    public void OriginalIsRequiredButEnglishInterjectionsRemain()
    {
        Assert.IsFalse(JapaneseOriginalLyricsPolicy.HasJapaneseLines(["Kimi wa zutto", "sora o miru"]));
        Assert.IsFalse(JapaneseOriginalLyricsPolicy.HasJapaneseLines(["I look at the sky", "Stay here"]));
        Assert.IsTrue(JapaneseOriginalLyricsPolicy.HasJapaneseLines(["空を見ている","風が吹く","Oh yeah","明日"]));
    }
    [TestMethod]
    public void UsesHistoricalVariantWithoutMovingWordTiming()
    {
        const string path="\u9053", oldPath="\u9053\U000E0101";
        var line = new LyricLine(2, 4, path + "\u3092") { Words = [new(2, 3, path), new(3, 4, "\u3092")] };
        var shown = LyricOriginalOrthography.Display(line, true);
        Assert.AreEqual(oldPath + "\u3092", shown.Text);
        Assert.AreEqual(new LyricWord(2, 3, oldPath), shown.Words[0]);
        Assert.AreEqual(new LyricWord(3, 4, "\u3092"), shown.Words[1]);
        Assert.AreEqual(oldPath, LyricOriginalOrthography.ToOldJapanese(oldPath));
        Assert.AreEqual(path + "\u3092", line.Text);
    }

    [TestMethod]
    public void SameMetadataRomanizedEntryCannotWinOverJapaneseOriginal()
    {
        var request=JapaneseOriginalLyricsPolicy.Localize(Req("Idol","THE BOOK 3",211));
        SearchResultItem Lrc(int id,string body)=>new(){Id=id,TrackName=request.Title,ArtistName=request.Artist,AlbumName=request.Album,Duration=211,SyncedLyrics=body};
        var latin=Lrc(1,"[00:01.00]sora o miru\n[00:02.00]kaze ga fuku");
        var native=Lrc(2,"[00:01.00]空を見ている\n[00:02.00]風が吹く");
        var selected=LrclibLyricsProvider.Select(request,[latin,native]).Result;
        Assert.IsNotNull(selected);Assert.AreEqual("LRCLIB:2",selected.TimingKey);
        Assert.IsNull(LrclibLyricsProvider.Select(request,[latin]).Result);
    }
}