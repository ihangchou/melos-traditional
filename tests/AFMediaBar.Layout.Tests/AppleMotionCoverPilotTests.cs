using Microsoft.VisualStudio.TestTools.UnitTesting;
using AFMediaBar.Views.Windows;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class AppleMotionCoverPilotTests
{
    [TestMethod]
    public void MatchesOnlyKnownExactAppleAlbumEditions()
    {
        Assert.AreEqual("lover", AppleMotionCoverPilot.ResolveKey("Taylor Swift","Lover"));
        Assert.AreEqual("showgirl", AppleMotionCoverPilot.ResolveKey("Taylor Swift","The Life of a Showgirl"));
        Assert.IsNull(AppleMotionCoverPilot.ResolveKey("Someone Else","Lover"));
        Assert.IsNull(AppleMotionCoverPilot.ResolveKey("Taylor Swift","Lover (Deluxe)"));
        Assert.IsNull(AppleMotionCoverPilot.ResolveKey("Taylor Swift",null));
        Assert.AreEqual("lover", AppleMotionCoverPilot.ResolveKey("Taylor Swift - Lover","Lover"));
        Assert.AreEqual("showgirl", AppleMotionCoverPilot.ResolveKey("Taylor Swift - The Life of a Showgirl","The Life of a Showgirl"));
        Assert.IsNull(AppleMotionCoverPilot.ResolveKey("Taylor Swift - reputation","Lover"));
        Assert.IsNull(AppleMotionCoverPilot.ResolveLocalFile("../lover"));
    }
}