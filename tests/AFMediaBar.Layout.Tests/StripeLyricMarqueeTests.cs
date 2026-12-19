using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AFMediaBar.Classes.Models;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class StripeLyricMarqueeTests
{
    [STATestMethod]
    public void StripeFollowsUnevenWordCuesAndDoesNotReverseUntilTheLineChanges()
    {
        var line = new LyricLine(10, 22, "A short first word, and a much longer part near the end") {
            Words = [new(10,11,"short"), new(15,17,"significantly"), new(20,22,"longer phrase near the finish")]
        };
        var canvas = new Canvas { ClipToBounds = true };
        var label = new TextBlock { FontSize = 15, Text = line.Text };
        canvas.Children.Add(label);
        canvas.Measure(new Size(130,26)); canvas.Arrange(new Rect(0,0,130,26));
        double X(double pos,LyricLine target)
        {
            StripeLyricFollow.Apply(label,canvas,target,StripeLyricFollow.Progress(target,pos,true,false));
            return ((TranslateTransform)label.RenderTransform).X;
        }
        Assert.AreEqual(0d,X(10,line));
        Assert.AreEqual(X(11,line),X(14,line),"Silence between cues must not advance the text.");
        double midway=X(17,line);
        Assert.IsTrue(midway<0);
        Assert.AreEqual(midway,X(17,line),"An unchanged clock (paused) must not move.");
        double end=X(22,line);
        Assert.IsTrue(end<midway);
        Assert.AreEqual(end,X(40,line),"Keep the last words visible after the line ends.");
        Assert.AreEqual(end,X(19,line),"Clock jitter must not reverse the current line.");
        var next = new LyricLine(22,27,line.Text);
        Assert.AreEqual(0d,X(22,next),"Even an identical repeated lyric restarts only when its line changes.");
        Assert.AreEqual(0d,StripeLyricFollow.ResolveOffset(95,130,1,0));
        Assert.IsNull(StripeLyricFollow.Progress(line,18,false,false));
        Assert.IsNull(StripeLyricFollow.Progress(line,18,true,true));
        Assert.AreEqual(.5,StripeLyricFollow.Progress(next,24.5,true,false)!.Value,.01);
    }

    [TestMethod]
    public void StripeRowsDoNotOptInToTheTitleMarqueeLoop()
    {
        var dir=new DirectoryInfo(AppContext.BaseDirectory);
        while(dir is not null && !File.Exists(Path.Combine(dir.FullName,"src","AFMediaBar.slnx"))) dir=dir.Parent;
        var doc=System.Xml.Linq.XDocument.Load(Path.Combine(dir!.FullName,"src","AFMediaBar","Views","Windows","DesktopMusicCardWindow.xaml"));
        foreach(var name in new[]{"BarPrimaryText","BarSecondaryText"})
        {
            var node=doc.Descendants().Single(e=>e.Attributes().Any(a=>a.Name.LocalName=="Name"&&a.Value==name));
            Assert.IsFalse(node.Attributes().Any(a=>a.Name.LocalName.StartsWith("HoverTitleMarquee.",StringComparison.Ordinal)));
            Assert.AreEqual("True",(string?)node.Parent!.Attribute("ClipToBounds"));
        }
    }
}