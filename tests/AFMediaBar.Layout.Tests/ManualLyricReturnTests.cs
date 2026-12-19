using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass] public class ManualLyricReturnTests
{
    [TestMethod]
    public void HighResolutionWheelAccumulatesFractionalNotchesAndChangesDirection()
    {
        var browse = new ManualLyricBrowse();
        var doc = new LyricDocument([new LyricLine(0, 3, "one"), new LyricLine(3, 6, "two")], LyricsSyncType.LineSynced, "fixture");
        var now = DateTimeOffset.UtcNow;
        Assert.AreEqual(0, browse.WheelSteps(doc, -34, now));
        Assert.AreEqual(0, browse.WheelSteps(doc, -34, now.AddMilliseconds(12)));
        Assert.AreEqual(1, browse.WheelSteps(doc, -60, now.AddMilliseconds(24)));
        Assert.AreEqual(0, browse.WheelSteps(doc, 60, now.AddMilliseconds(36)));
        Assert.AreEqual(-1, browse.WheelSteps(doc, 60, now.AddMilliseconds(48)));
        Assert.AreEqual(2, browse.WheelSteps(doc, -240, now.AddMilliseconds(60)));
    }

    [TestMethod]
    public void IdleReturnUsesLatestLivePlaybackAndExtendsAfterEveryWheelEvent()
    {
        var lines=Enumerable.Range(0,12).Select(i=>new LyricLine(i*3,i*3+3,$"Line {i}")).ToArray();
        var doc=new LyricDocument(lines,LyricsSyncType.LineSynced,"test");
        var b=new ManualLyricBrowse();var t=DateTimeOffset.UtcNow;
        Assert.IsTrue(b.Move(doc,4,5,t));var browse=b.Current(doc,t,out var returned);
        Assert.IsFalse(returned);Assert.AreEqual(lines[6],browse);
        var rows=TaskbarFullPanelWindow.ResolveContextLyricLines(doc,browse,browse!.Start+.001);
        Assert.AreEqual(lines[5],rows.Previous);Assert.AreEqual(lines[7],rows.Next);
        Assert.IsTrue(b.Move(doc,9,1,t.AddSeconds(5)));
        Assert.AreEqual(TimeSpan.FromSeconds(5),b.Remaining(doc,t.AddSeconds(6)));
        Assert.AreEqual(lines[7],b.Current(doc,t.AddSeconds(10),out returned));
        Assert.IsFalse(returned);
        Assert.IsNull(b.Current(doc,t.AddSeconds(11),out returned));Assert.IsTrue(returned);
        Assert.IsNull(b.Current(doc,t.AddSeconds(12),out returned));Assert.IsFalse(returned);
        // Next scroll is anchored to live playback 27s, not the previous browsed line.
        Assert.IsTrue(b.Move(doc,27,-1,t.AddSeconds(12)));
        Assert.AreEqual(lines[8],b.Current(doc,t.AddSeconds(12)));
    }
    [TestMethod]
    public void SongChangeAndExplicitSeekNeverEmitAnIdleReturn()
    {
        var doc=new LyricDocument([new(0,3,"A"),new(3,6,"B")],LyricsSyncType.LineSynced,"test");
        var b=new ManualLyricBrowse();var t=DateTimeOffset.UtcNow;
        b.Move(doc,0,1,t);b.Reset();
        Assert.IsNull(b.Current(doc,t.AddSeconds(7),out bool returned));Assert.IsFalse(returned);
        b.Move(doc,0,1,t);Assert.IsNull(b.Current(doc with {Lines=doc.Lines.ToArray()},t.AddSeconds(7),out returned));Assert.IsFalse(returned);
    }
}