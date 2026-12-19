using Microsoft.VisualStudio.TestTools.UnitTesting;
using AFMediaBar.Classes.Services;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class AppleMusicBackgroundSeekTests
{
    [TestMethod]
    public void RestoresUnexpectedActivationButDoesNotOverrideIntentionalUserInput()
    {
        Assert.IsTrue(AppleMusicBackgroundSeek.ShouldRestore(false,true,false,true,false));
        Assert.IsTrue(AppleMusicBackgroundSeek.ShouldRestore(false,false,true,true,false));
        Assert.IsFalse(AppleMusicBackgroundSeek.ShouldRestore(false,true,true,true,true));
        Assert.IsFalse(AppleMusicBackgroundSeek.ShouldRestore(true,true,false,true,false));
        Assert.IsFalse(AppleMusicBackgroundSeek.ShouldRestore(false,false,false,true,false));
    }
}