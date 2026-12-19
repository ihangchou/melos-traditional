using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class LyricCueLandingTests
{
    private const string Apple = "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App";

    [TestMethod]
    [DataRow(6.97,9.0,183.0,7.0)]
    [DataRow(6.2,6.9,183.0,6.2)]
    [DataRow(24.0,28.0,183.0,24.0)]
    [DataRow(182.7,184.0,183.0,182.7)]
    public void AvoidsReturningToPreludeOrSkippingShortCue(double start,double end,double duration,double expected)
    {
        var cue = new LyricLine(start,end,"vocal");
        Assert.AreEqual(expected,LyricCueLanding.Resolve(Apple,cue,duration),.001);
        Assert.AreEqual(start,LyricCueLanding.Resolve("Another player",cue,duration),.001);
    }
}