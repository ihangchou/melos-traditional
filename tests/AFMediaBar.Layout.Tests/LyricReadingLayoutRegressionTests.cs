using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml.Linq;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Layout;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Classes.Settings;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public class LyricReadingLayoutRegressionTests
{
    [TestMethod]
    public void AppleHandoverRejectsOutgoingClockAndAcceptsNewSong()
    {
        var gate = new AppleMusicTrackHandover();
        var t = DateTimeOffset.UtcNow;
        Assert.IsFalse(gate.ShouldWait("SPECIALZ", "SPECIALZ - Single", 237, 239, t, t));
        Assert.IsTrue(gate.ShouldWait("Majesty", "Queen (Deluxe)", 237, 239, t, t.AddMilliseconds(20)));
        Assert.IsTrue(gate.ShouldWait("Majesty", "Queen (Deluxe)", 0, 0, default, t.AddMilliseconds(30)));
        Assert.IsFalse(gate.ShouldWait("Majesty", "Queen (Deluxe)", 0, 295, t.AddMilliseconds(83), t.AddMilliseconds(90)));
        Assert.IsFalse(gate.ShouldWait("Majesty", "Queen (Deluxe)", 0, 295, t.AddMilliseconds(83), t.AddMilliseconds(91)));
    }

    [TestMethod]
    public void SameLengthTrackWithFreshClockDoesNotGetStuck()
    {
        var gate = new AppleMusicTrackHandover();
        var t = DateTimeOffset.UtcNow;
        Assert.IsFalse(gate.ShouldWait("A", "Same Album", 80, 200, t, t));
        Assert.IsFalse(gate.ShouldWait("B", "Same Album", 0, 200, t.AddMilliseconds(20), t.AddMilliseconds(30)));
        Assert.IsTrue(gate.ShouldWait("C", "Same Album", 0, 200, t.AddMilliseconds(20), t.AddMilliseconds(40)));
        Assert.IsFalse(gate.ShouldWait("C", "Same Album", 0, 200, t.AddMilliseconds(20), t.AddSeconds(3)));
    }

    [STATestMethod]
    public void OutgoingArtworkCannotMasqueradeAsIncomingRelease()
    {
        var a = new System.Windows.Media.DrawingImage();
        var b = new System.Windows.Media.DrawingImage();
        Assert.IsTrue(AppleMusicTrackHandover.IsOutgoingArtwork(a, a));
        Assert.IsFalse(AppleMusicTrackHandover.IsOutgoingArtwork(b, a));
        Assert.IsFalse(AppleMusicTrackHandover.IsOutgoingArtwork(b, null));
    }

    [STATestMethod]
    public void JapaneseAndKoreanSubtitlesSplitAndWrapInRealCardTextBlocks()
    {
        var rows = new[]
        {
            new LyricLine(0, 3, "\u541b\u306e\u540d") { Romanization = "kimi no na wa", Translation = "\u4f60\u7684\u540d\u5b57" },
            new LyricLine(0, 3, "\uc0ac\ub791\ud574") { Romanization = "saranghae", Translation = "\u6211\u611b\u4f60" }
        };
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "src", "AFMediaBar.slnx"))) root = root.Parent;
        var xaml = XDocument.Load(Path.Combine(root!.FullName, "src", "AFMediaBar", "Views", "Windows", "DesktopMusicCardWindow.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        foreach (var name in new[] { "WideCurrentSubText", "WidePrevSubText", "WideNextSubText", "CurrentSubLyricText" })
        {
            var element = new XElement(xaml.Descendants().Single(e => (string?)e.Attribute(x + "Name") == name));
            element.Add(new XAttribute(XNamespace.Xmlns + "x", x.NamespaceName));
            var block = (TextBlock)XamlReader.Parse(element.ToString());
            block.Visibility = Visibility.Visible;
            Assert.AreEqual(TextWrapping.Wrap, block.TextWrapping, name);
            Assert.AreEqual(TextTrimming.None, block.TextTrimming, name);
            foreach (var row in rows)
            {
                var resolved = LyricLanguagePresentationPolicy.ResolveLine(row, LyricsLanguageMode.Bilingual, multiline: true);
                Assert.AreEqual(row.Romanization + "\n" + row.Translation, resolved.SecondaryText);
                Assert.AreSame(row, resolved.TimingLine);
                block.Text = resolved.SecondaryText;
                block.Measure(new Size(450, double.PositiveInfinity));
                double baseHeight = block.DesiredSize.Height;
                Assert.IsTrue(baseHeight > 22, name + " clips the second row");
                block.Text = string.Join(" ", Enumerable.Repeat(row.Romanization, 14)) + "\n" + row.Translation;
                block.Measure(new Size(160, double.PositiveInfinity));
                Assert.IsTrue(block.DesiredSize.Height > baseHeight, name + " clips a long reading");
            }
        }
    }

    [TestMethod]
    public void FlagshipLyricsGainVerticalRoomWithoutWideningWindow()
    {
        var lyrics = DesktopCardLayoutPolicy.Resolve(DesktopCardStyle.FlagshipWidescreen, 1, true);
        var plain = DesktopCardLayoutPolicy.Resolve(DesktopCardStyle.FlagshipWidescreen, 1, false);
        Assert.AreEqual(plain.BaseWidth, lyrics.BaseWidth);
        Assert.IsTrue(lyrics.BaseHeight >= plain.BaseHeight + 32);
    }
    [TestMethod]
    public void ChineseOriginalUsesPhraseAwareTraditionalAndKeepsSyllableTimes()
    {
        var source = new LyricLine(1, 8, "\u7687\u540e\u540e\u6765\u7406\u53d1")
        {
            Words = [new(1, 3, "\u7687\u540e"), new(3, 5, "\u540e\u6765"), new(5, 8, "\u7406\u53d1")]
        };
        var line = LyricOriginalOrthography.Display(source, true);
        Assert.AreEqual("\u7687\u540e\u5f8c\u4f86\u7406\u9aee", line.Text);
        Assert.AreEqual("\u7687\u540e", line.Words[0].Text);
        Assert.AreEqual("\u5f8c\u4f86", line.Words[1].Text);
        Assert.AreEqual("\u7406\u9aee", line.Words[2].Text);
        Assert.AreEqual(5d, line.Words[2].Start);
        Assert.AreEqual(8d, line.Words[2].End);
        Assert.AreEqual("\u7687\u540e\u540e\u6765\u7406\u53d1", source.Text);
    }

    [TestMethod]
    public void JapaneseUsesKyujitaiIncludingContextAndPreservesKanaAndReading()
    {
        var source = new LyricLine(0, 2, "\u56fd\u306e\u5b66\u6821\u3067\u5f01\u660e")
        { Romanization = "kuni no gakkou de benmei" };
        var shown = LyricOriginalOrthography.Display(source, true);
        Assert.AreEqual("\u570b\u306e\u5b78\u6821\u3067\u8faf\u660e", shown.Text);
        Assert.AreEqual(source.Romanization, shown.Romanization);
        var kanjiOnly = new LyricLine(2, 3, "\u65e7\u5b57\u4f53");
        var document = new LyricDocument([source, kanjiOnly], LyricsSyncType.LineSynced, "test");
        Assert.AreEqual("\u820a\u5b57\u9ad4", LyricOriginalOrthography.Display(kanjiOnly, true, document).Text);
    }

    [STATestMethod]
    public void LongEnglishPrimaryGetsNewHeightBeforeTranslationIsArranged()
    {
        var stage = new AFMediaBar.Components.KineticLyricPresenter { WrapLongLyrics = true, EditorialWeight = true };
        var sub = new TextBlock { Text = "\u7e41\u9ad4\u4e2d\u6587\u7ffb\u8b6f", FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
        var rows = new StackPanel { Children = { stage, sub } };
        double Layout(string english, double width)
        {
            stage.SetLine(english, false);
            // Detached test trees have no dispatcher-driven parent layout pass.
            rows.InvalidateMeasure();
            rows.Measure(new Size(width, double.PositiveInfinity));
            rows.Arrange(new Rect(0, 0, width, rows.DesiredSize.Height));
            double top = sub.TranslatePoint(new Point(), rows).Y;
            double bottom = stage.TranslatePoint(new Point(0, stage.ActualHeight), rows).Y;
            Assert.IsTrue(top >= bottom + 3, "Translation starts above the primary lyric's last line.");
            return stage.ActualHeight;
        }
        double shortHeight = Layout("The river", 220);
        double longHeight = Layout("I still remember how the river shone when the evening light moved through the trees and the city grew quiet.", 220);
        Assert.IsTrue(longHeight >= shortHeight * 2, $"short={shortHeight}, long={longHeight}, wrapped={stage.IsWrapped}, desired={stage.DesiredSize}");
        Assert.IsTrue(stage.IsWrapped);
        var overlaySource = new TextBlock { Text = "A very long English lyric that cannot fit", TextWrapping = TextWrapping.Wrap, FontSize = 17 };
        overlaySource.Measure(new Size(90, 200));
        overlaySource.Arrange(new Rect(0, 0, 90, overlaySource.DesiredSize.Height));
        Assert.IsTrue(AFMediaBar.Components.EditorialTextOutlineOverlay.NeedsNativeWrap(overlaySource, 1));
    }

    [STATestMethod]
    public void DisabledUpdaterCannotStartChecksDownloadsOrInstallers()
    {
        using var updater = new AFMediaBar.Classes.Services.Updates.UpdateService(null!, null!, null!, null!, null!)
            { UpdateLockPresent = () => true };
        // Null collaborators intentionally prove locked actions do not touch network, storage or installer.
        updater.Start();
        updater.CheckAsync(false).GetAwaiter().GetResult();
        updater.CheckAsync(true).GetAwaiter().GetResult();
        updater.StartDownload();
        updater.RequestInstallAndExit();
        Assert.IsFalse(updater.TryLaunchPendingInstallOnStartupAsync().GetAwaiter().GetResult());
        Assert.IsFalse(updater.OpenManualDownloadPage(true));
        Assert.IsTrue(updater.BuiltInUpdatesDisabled);
    }
}