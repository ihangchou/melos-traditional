using AFMediaBar.Classes.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public class AppleMusicFollowTests
{
    [TestMethod]
    public void FollowsOnlyStableProcessTransitionsAndIgnoresUnknown()
    {
        var d=new AppleMusicPresenceDebouncer();
        Assert.IsNull(d.Observe(false));Assert.AreEqual(false,d.Observe(false));
        Assert.IsNull(d.Observe(true));Assert.AreEqual(true,d.Observe(true));
        Assert.IsNull(d.Observe(true));Assert.IsNull(d.Observe(false));
        Assert.IsNull(d.Observe(null));Assert.IsNull(d.Observe(false));Assert.AreEqual(false,d.Observe(false));
        Assert.IsNull(d.Observe(false));Assert.IsNull(d.Observe(true));Assert.AreEqual(true,d.Observe(true));
    }
}