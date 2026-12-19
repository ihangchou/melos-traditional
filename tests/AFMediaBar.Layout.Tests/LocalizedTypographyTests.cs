using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Classes.Settings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;
[TestClass]
public class LocalizedTypographyTests
{
    [TestMethod]
    public void LanguageUsesDocumentForKanjiOnlyLinesAndLeavesChineseAlone()
    {
        var ja = new LyricDocument([new(0,1,"\u541b\u306e\u540d\u306f"), new(1,2,"\u65e5\u672c")], LyricsSyncType.LineSynced, "LRC");
        Assert.AreEqual("ja", LocalizedLyricTypography.ScriptFor("\u65e5\u672c", ja));
        Assert.AreEqual("ko", LocalizedLyricTypography.ScriptFor("\uc0ac\ub791\ud574", ja));
        Assert.AreEqual("", LocalizedLyricTypography.ScriptFor("Love", ja));
        Assert.AreEqual("", LocalizedLyricTypography.ScriptFor("\u982d\u9aee", null));
    }
    [STATestMethod]
    public void JapaneseAndKoreanGlyphsUseTheirOwnFontAndChineseRemainsTraditional()
    {
        var settings = AppearanceSettings.Default with { CjkFont = CjkFontPreset.NotoSansTc, ApplyFontsToPlayerAndLyrics = true };
        var uri = new Uri(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AFMediaBar", "Fonts") + System.IO.Path.DirectorySeparatorChar);
        var basis = new FontFamily(uri, settings.ResolvePlayerFontFamilySource("Segoe UI").Replace("pack://application:,,,/Resources/Fonts/", "./"));
        foreach (var sample in new[] { ("ja", "ja-JP", "\u65e5\u672c\u8a9e\u3067\u3059", "Yu Gothic"), ("ko","ko-KR","\uc548\ub155\ud558\uc138\uc694","Malgun Gothic"), ("","zh-TW","\u982d\u9aee","Noto Sans TC") })
        {
            var f = LocalizedLyricTypography.For(basis, sample.Item1);
            var text = new FormattedText(sample.Item3, CultureInfo.GetCultureInfo(sample.Item2), FlowDirection.LeftToRight,
                new Typeface(f, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal), 32, Brushes.White,1);
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open()) dc.DrawText(text, new Point());
            var names = new List<string>();
            void Collect(Drawing node) { if (node is GlyphRunDrawing glyph) names.AddRange(glyph.GlyphRun.GlyphTypeface.FamilyNames.Values); if (node is DrawingGroup group) foreach(var child in group.Children) Collect(child); }
            Collect(drawing);
            Assert.IsTrue(names.Any(n => n.Contains(sample.Item4, StringComparison.OrdinalIgnoreCase)), string.Join(", ",names));
            Assert.IsFalse(sample.Item1.Length > 0 && names.Any(n => n.Contains("Noto Sans TC")), string.Join(", ",names));
        }
    }
    [TestMethod]
    public void BothReadingsAndTranslationRemainVisibleForJapaneseAndKorean()
    {
        var ja = new LyricLine(0, 2, "\u541b\u306e\u540d") { Romanization="kimi no na", Translation="\u4f60\u7684\u540d\u5b57" };
        Assert.AreEqual("kimi no na  \u00b7  \u4f60\u7684\u540d\u5b57", LocalLyricRomanization.Combined(ja, ja.Translation!));
        var ko = new LyricLine(0, 2, "\uc0ac\ub791\ud574") { Romanization="saranghae", Translation="\u611b\u4f60" };
        Assert.AreEqual("saranghae  \u00b7  \u611b\u4f60", LocalLyricRomanization.Combined(ko, ko.Translation!));
        var en = new LyricLine(0,2,"Love"){ Romanization="Love", Translation="\u611b" };
        Assert.AreEqual("\u611b", LocalLyricRomanization.Combined(en,en.Translation!));
    }
    [TestMethod]
    public async Task OfflineRomanizationPreservesTimingAndProviderReadings()
    {
        var a = new LyricLine(1.2, 3.4, "\u541b\u306e\u540d\u306f") { Translation = "\u4f60\u7684\u540d\u5b57", Words = [new(1.2, 3.4, "\u541b")] };
        var b = new LyricLine(3.4, 5, "\uc0ac\ub791\ud574");
        var c = new LyricLine(5, 7, "\uc548\ub155\ud558\uc138\uc694") { Romanization = "provider-reading" };
        var doc = new LyricDocument([a,b,c], LyricsSyncType.MixedSynced, "TEST");
        var result = await LocalLyricRomanization.EnrichAsync(new LyricsResult("TEST", doc), CancellationToken.None);
        Assert.AreEqual("kimi no na wa", result.Document.Lines[0].Romanization);
        Assert.AreEqual("saranghae", result.Document.Lines[1].Romanization);
        Assert.AreEqual("provider-reading", result.Document.Lines[2].Romanization);
        Assert.AreEqual(a.Start, result.Document.Lines[0].Start);
        Assert.AreEqual(a.End, result.Document.Lines[0].End);
        Assert.AreSame(a.Words, result.Document.Lines[0].Words);
        Assert.AreEqual(a.Text, result.Document.Lines[0].Text);
        Assert.AreEqual(a.Translation, result.Document.Lines[0].Translation);
    }
}