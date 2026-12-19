using Microsoft.VisualStudio.TestTools.UnitTesting;
using AFMediaBar.Classes.Settings;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class CustomWheelVolumeTests
{
    [TestMethod]
    public void DisabledTrayActionSurvivesNormalization()
    {
        var settings = GlobalInteractionSettings.Default with { TrayPrimaryWheelAction = TrayWheelBehavior.Disabled, PrimaryWheelAction = WheelAction.Disabled };
        var normalized = settings.Normalize();
        Assert.AreEqual(TrayWheelBehavior.Disabled, normalized.TrayPrimaryWheelAction);
        Assert.AreEqual(WheelAction.Disabled, normalized.PrimaryWheelAction);
    }
}
