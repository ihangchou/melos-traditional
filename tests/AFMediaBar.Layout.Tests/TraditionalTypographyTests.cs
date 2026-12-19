using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AFMediaBar.Classes.Settings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class TraditionalTypographyTests
{
    [TestMethod]
    public void TraditionalChinesePresetPrecedesSimplifiedFallbackAndKeepsInter()
    {
        var settings = AppearanceSettings.Default with
        {
            CjkFont = CjkFontPreset.NotoSansTc,
            ApplyFontsToPlayerAndLyrics = true
        };
        Assert.AreEqual(CjkFontPreset.NotoSansTc, settings.Normalize().CjkFont);
        var player = settings.ResolvePlayerFontFamilySource("Segoe UI");
        Assert.IsTrue(player.IndexOf("#Inter", StringComparison.Ordinal) < player.IndexOf("Noto Sans TC", StringComparison.Ordinal));
        Assert.IsTrue(player.IndexOf("Noto Sans TC", StringComparison.Ordinal) < player.IndexOf("#Noto Sans SC", StringComparison.Ordinal));
        StringAssert.Contains(settings.ResolveFontFamilySource("Segoe UI"), "Noto Sans TC");
        StringAssert.Contains(settings.ResolveFocusCjkFontCss(), "Noto Sans TC");
        var css = settings.ResolveFocusFontFamilyCss();
        Assert.IsTrue(css.StartsWith("\"Inter\"", StringComparison.Ordinal));
        Assert.IsTrue(css.IndexOf("Noto Sans TC", StringComparison.Ordinal) < css.IndexOf("Noto Sans SC", StringComparison.Ordinal));
    }

    [STATestMethod]
    public void InstalledTraditionalFontRendersMixedLyricsWithCorrectGlyphFamilies()
    {
        if (!Fonts.SystemFontFamilies.Any(f => f.Source == "Noto Sans TC"))
            Assert.Inconclusive("Noto Sans TC is not installed on this test machine.");
        var settings = AppearanceSettings.Default with { CjkFont = CjkFontPreset.NotoSansTc, ApplyFontsToPlayerAndLyrics = true };
        var source = settings.ResolvePlayerFontFamilySource("Segoe UI").Replace("pack://application:,,,/Resources/Fonts/", "./", StringComparison.OrdinalIgnoreCase);
        var fontsDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AFMediaBar", "Fonts");
        var family = new FontFamily(new Uri(fontsDir + System.IO.Path.DirectorySeparatorChar), source);
        var face = new Typeface(family, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var text = new FormattedText("I love you \u982d\u9aee\u767c\u5149\u5f8c\u4f86", CultureInfo.GetCultureInfo("zh-TW"), FlowDirection.LeftToRight, face, 36, Brushes.White, 1.0);
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open()) dc.DrawText(text, new Point());
        var glyphs = new List<GlyphRun>();
        void Collect(Drawing node) {
            if (node is GlyphRunDrawing glyph) glyphs.Add(glyph.GlyphRun);
            if (node is DrawingGroup group) foreach (var child in group.Children) Collect(child);
        }
        Collect(drawing);
        var actual = string.Join(", ", glyphs.Select(run => $"{run.GlyphTypeface.FontUri} ({run.GlyphTypeface.Weight})"));
        Assert.IsTrue(glyphs.Any(run => run.Characters.Contains('I') && run.GlyphTypeface.FamilyNames.Values.Any(n => n.Contains("Inter"))), actual);
        Assert.IsTrue(glyphs.Any(run => run.Characters.Contains('\u9aee') && run.GlyphTypeface.FamilyNames.Values.Any(n => n.Contains("Noto Sans TC"))), actual);
    }
}