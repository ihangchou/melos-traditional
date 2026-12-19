using Microsoft.VisualStudio.TestTools.UnitTesting;
using AFMediaBar.Components;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class CustomTitleMarqueeTests
{
    [TestMethod]
    public void AutoScrollOnlyTravelsActualOverflow()
    {
        Assert.AreEqual(0d, HoverTitleMarquee.ResolveAutomaticTravel(140, 200).Distance);
        Assert.AreEqual(0d, HoverTitleMarquee.ResolveAutomaticTravel(500, 0).Distance);
        var plan = HoverTitleMarquee.ResolveAutomaticTravel(340, 200);
        Assert.AreEqual(140d, plan.Distance);
        Assert.AreEqual(5d, plan.Travel.TotalSeconds);
    }

    [STATestMethod]
    public void TitleLoopMovesInOneDirectionOverOneCompleteCopy()
    {
        var loop = HoverTitleMarquee.CreateTitleLoop(310, 28);
        Assert.AreEqual(3, loop.KeyFrames.Count);
        Assert.AreEqual(0d, loop.KeyFrames[0].Value);
        Assert.AreEqual(0d, loop.KeyFrames[1].Value);
        Assert.AreEqual(-310d, loop.KeyFrames[2].Value);
        Assert.IsTrue(loop.RepeatBehavior == System.Windows.Media.Animation.RepeatBehavior.Forever);
        for(int i=1; i<loop.KeyFrames.Count; i++)
            Assert.IsTrue(loop.KeyFrames[i].Value <= loop.KeyFrames[i-1].Value);
    }
    [STATestMethod]
    public void TitleLoopUsesASecondCopyAndClearsItWhenTheTitleFits()
    {
        const System.Reflection.BindingFlags members = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var label = new System.Windows.Controls.TextBlock { Text = "A long track title that needs two copies for a continuous cycle", Width = 130, FontSize = 16 };
        var host = new System.Windows.Controls.Canvas { ClipToBounds = true };
        host.Children.Add(label);
        host.Measure(new System.Windows.Size(130,24)); host.Arrange(new System.Windows.Rect(0,0,130,24));
        HoverTitleMarquee.SetAutoScroll(label, true);
        var type = typeof(HoverTitleMarquee).GetNestedType("Interaction", System.Reflection.BindingFlags.NonPublic)!;
        var behavior = Activator.CreateInstance(type, members | System.Reflection.BindingFlags.Public, null, [label], null)!;
        type.GetField("_viewport",members)!.SetValue(behavior,host);
        type.GetMethod("RevealTitle",members)!.Invoke(behavior,null);
        Assert.AreEqual(2,host.Children.Count);
        var duplicate = (System.Windows.Controls.TextBlock)host.Children[1];
        Assert.AreEqual(label.Text,duplicate.Text);
        Assert.AreSame(label.RenderTransform,duplicate.RenderTransform);
        Assert.IsTrue(System.Windows.Controls.Canvas.GetLeft(duplicate) > label.Width);
        type.GetMethod("Restore",members)!.Invoke(behavior,null);
        label.Text = "Short";
        type.GetMethod("RevealTitle",members)!.Invoke(behavior,null);
        Assert.AreEqual(1,host.Children.Count);
    }

}
