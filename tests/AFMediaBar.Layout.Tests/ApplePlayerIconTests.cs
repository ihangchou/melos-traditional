using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class ApplePlayerIconTests
{
    [DataTestMethod]
    [DataRow("Pin20")]
    [DataRow("PinOff20")]
    [DataRow("Speaker120")]
    [DataRow("Speaker220")]
    [DataRow("SpeakerMute20")]
    [DataRow("FullScreenMaximize20")]
    [DataRow("Grid24")]
    [DataRow("Dismiss16")]
    [DataRow("Settings24")]
    [DataRow("MusicNote216")]
    public void SmallControlsAndDynamicStatesUseTheVectorFamily(string symbol)
    {
        Assert.IsTrue(ApplePlayerIcon.OwnsSymbol(symbol));
        Assert.IsFalse(ApplePlayerIcon.OwnsSymbol("Unrecognised"));
    }
}