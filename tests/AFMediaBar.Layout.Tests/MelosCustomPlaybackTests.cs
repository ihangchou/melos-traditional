using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class MelosCustomPlaybackTests
{
    [TestMethod]
    public void AppleMusicAlbumMustNotBeDiscardedWhenCarrierHasEmptyAlbum()
    {
        var source = AppleMusicTimeline.SourceId;
        Assert.AreEqual("Songs About Jane", MediaSnapshotBuilder.ResolveEffectiveAlbumTitle(source, "", "Maroon 5 \u2014 Songs About Jane"));
        Assert.AreEqual("Live", MediaSnapshotBuilder.ResolveEffectiveAlbumTitle(source, "Live", "Maroon 5 \u2014 Songs About Jane"));
        Assert.AreEqual("", MediaSnapshotBuilder.ResolveEffectiveAlbumTitle(source, "", "Maroon 5"));
    }
    [TestMethod]
    public void ScrubberMatchesOnlySameTrackAndArtist()
    {
        var track = MediaSnapshot.Disconnected with { IsConnected=true, SourceId=AppleMusicTimeline.SourceId, Title="This Love", Artist="Maroon 5 \u2014 Songs About Jane", Duration=206 };
        Assert.IsTrue(AppleMusicScrubber.MetadataMatches("This Love","Maroon 5 \u2014 Songs About Jane",track));
        Assert.IsFalse(AppleMusicScrubber.MetadataMatches("She Will Be Loved", "Maroon 5 \u2014 Songs About Jane",track));
        Assert.IsFalse(AppleMusicScrubber.MetadataMatches("This Love", "Different artist \u2014 Songs About Jane",track));
    }
    [STATestMethod]
    public void LongKaraokeLineWrapsAndRetainsEveryTokenWhileSeekProgressStaysCorrect()
    {
        var line = new LyricLine(2, 10, "This is an unusually lengthy lyric which should never disappear off the right edge while we are singing the entire sentence together.");
        var stage = new KineticLyricPresenter { WrapLongLyrics = true, LyricFontFamily = new FontFamily("Segoe UI"), VerticalAlignment = VerticalAlignment.Center };
        var root = new Grid { Children = {stage} };
        stage.SetLine(line.Text, false, line);
        stage.SetProgress(0.5, true, true, 0.65);
        var size=new Size(260, 175);
        root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
        root.InvalidateMeasure(); root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
        Assert.IsTrue(stage.IsWrapped);
        var tokens = new List<TextBlock>();
        void Walk(DependencyObject el) { if(el is TextBlock b) tokens.Add(b); else for(int i=0;i<VisualTreeHelper.GetChildrenCount(el);i++) Walk(VisualTreeHelper.GetChild(el,i)); }
        Walk(stage);
        Assert.AreEqual(line.Text, string.Concat(tokens.Select(b=>b.Text.Replace('\u00a0',' '))));
        var bounds=tokens.Select(b=>new { P=b.TranslatePoint(default,stage), b.ActualWidth, b.ActualHeight }).ToArray();
        Assert.IsTrue(bounds.Select(b=>Math.Round(b.P.Y)).Distinct().Count()>1);
        Assert.IsTrue(bounds.All(b=>b.P.X>=-1 && b.P.X+b.ActualWidth<=stage.ActualWidth+2), string.Join(", ",bounds.Select(x=>$"{x.P.X:F1}+{x.ActualWidth:F1}")));
        var baseline = new KineticLyricPresenter { LyricFontFamily = new FontFamily("Segoe UI"), VerticalAlignment = VerticalAlignment.Center };
        baseline.SetLine(line.Text, false, line);
        baseline.Measure(size); baseline.Arrange(new Rect(size)); baseline.UpdateLayout();
        Assert.AreEqual(baseline.ResolveProgress(line,6)!.Value, stage.ResolveProgress(line,6)!.Value, 0.001);
    }
}