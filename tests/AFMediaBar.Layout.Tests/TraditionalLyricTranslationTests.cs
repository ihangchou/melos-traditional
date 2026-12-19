using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Classes.Settings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class TraditionalLyricTranslationTests
{
    [DataTestMethod]
    [DataRow("皇后后来去理发", "皇后後來去理髮")]
    [DataRow("我只想要一只猫", "我只想要一隻貓")]
    [DataRow("干杯以后，把衣服晾干", "乾杯以後，把衣服晾乾")]
    [DataRow("头发飞扬，出发吧", "頭髮飛揚，出發吧")]
    [DataRow("Hello, world!", "Hello, world!")]
    [DataRow("さよなら、東京", "さよなら、東京")]
    [DataRow("原本就是繁體中文", "原本就是繁體中文")]
    public void PhraseContextIsPreserved(string source, string expected)
    {
        var line = new LyricLine(1, 4, "Original") { Translation = source };
        Assert.AreEqual(expected, TraditionalLyricTranslation.Display(line, true));
        Assert.AreEqual(source, TraditionalLyricTranslation.Display(line, false));
        Assert.AreEqual(source, line.Translation);
    }

    [DataTestMethod]
    [DataRow("\"別走\"，她說。", "「別走」，她說。")]
    [DataRow("她說“別走”，又說＂等等＂", "她說「別走」，又說「等等」")]
    [DataRow("保留「別走」與 12\" 螢幕", "保留「別走」與 12\" 螢幕")]
    [DataRow("An \"English\" translation", "An \"English\" translation")]
    public void ChineseTranslationUsesCornerQuotesButNeverChangesSungText(string translation, string expected)
    {
        const string original = "Original \"quoted\" lyrics";
        var line = new LyricLine(1, 4, original) { Translation = translation, Words = [new(1, 4, original)] };
        Assert.AreEqual(expected, TraditionalLyricTranslation.Display(line, true));
        Assert.AreEqual(expected, TraditionalLyricTranslation.Display(line, false));
        Assert.AreEqual(translation, line.Translation);
        Assert.AreEqual(original, line.Words[0].Text);
        Assert.AreEqual(original, line.Text);
    }

    [TestMethod]
    public void BilingualAndTranslationFirstKeepOriginalTiming()
    {
        var previous = SettingsManager.Current.TraditionalChineseTranslations;
        try
        {
            var words = new[]{new LyricWord(1, 2, "Hello"), new LyricWord(2, 4, " world")};
            var line = new LyricLine(1, 4, "Hello world") { Translation = "头发飞扬，出发吧", Romanization = "hello", Words = words };
            SettingsManager.Current.TraditionalChineseTranslations = true;
            var bilingual = LyricLanguagePresentationPolicy.ResolveLine(line, LyricsLanguageMode.Bilingual);
            Assert.AreEqual("Hello world", bilingual.PrimaryText);
            Assert.AreEqual("頭髮飛揚，出發吧", bilingual.SecondaryText);
            Assert.AreSame(line, bilingual.TimingLine);
            var primary = LyricLanguagePresentationPolicy.ResolveLine(line, LyricsLanguageMode.TranslationFirst);
            Assert.AreEqual("頭髮飛揚，出發吧", primary.PrimaryText);
            Assert.AreEqual(1d, primary.TimingLine!.Start);
            Assert.AreEqual(4d, primary.TimingLine.End);
            Assert.AreEqual(0, primary.TimingLine.Words.Count);
            Assert.AreEqual("头发飞扬，出发吧", line.Translation);
            Assert.AreSame(words, line.Words);
            SettingsManager.Current.TraditionalChineseTranslations = false;
            Assert.AreEqual("头发飞扬，出发吧", LyricLanguagePresentationPolicy.ResolveLine(line, LyricsLanguageMode.Bilingual).SecondaryText);
        }
        finally { SettingsManager.Current.TraditionalChineseTranslations = previous; }
    }
    [TestMethod]
    public void PresenterAndLiveToggleChangeOnlyTranslation()
    {
        var previous = SettingsManager.Current.TraditionalChineseTranslations;
        try
        {
            var words = new[] { new LyricWord(0, 1, "I"), new LyricWord(1, 3, "care") };
            var line = new LyricLine(0, 3, "I care") { Words = words, Translation = "我只想要一只猫", Romanization = "abc" };
            var result = new LyricsResult("Test", new LyricDocument(new[] { line }, LyricsSyncType.SyllableSynced, "test"));
            var presenter = new LyricLinePresenter();
            SettingsManager.Current.TraditionalChineseTranslations = true;
            var update = presenter.Update(result, 1.0);
            Assert.AreEqual("我只想要一隻貓", update.TranslationText);
            Assert.AreEqual("I care", update.Text);
            Assert.AreEqual("abc", update.RomanizationText);
            Assert.AreSame(line, update.CurrentLine);
            Assert.AreEqual(0d, line.Start);
            Assert.AreEqual(3d, line.End);
            Assert.AreSame(words, line.Words);
            Assert.IsTrue(SettingsManager.Current.Clone().TraditionalChineseTranslations);
            Assert.AreEqual("I care", LyricLanguagePresentationPolicy.ResolveLine(line, LyricsLanguageMode.OriginalOnly).PrimaryText);
            SettingsManager.Current.TraditionalChineseTranslations = false;
            var toggled = presenter.Update(result, 1.0);
            Assert.IsTrue(toggled.Changed);
            Assert.AreEqual("我只想要一只猫", toggled.TranslationText);
        }
        finally { SettingsManager.Current.TraditionalChineseTranslations = previous; }
    }
}