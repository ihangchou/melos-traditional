using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class PlayerHoverVisualTests
{
    [TestMethod]
    public void DesktopAndTaskbarControlsDoNotUseUnderlineAdorners()
    {
        var repo=new DirectoryInfo(AppContext.BaseDirectory);
        while(repo is not null&&!File.Exists(Path.Combine(repo.FullName,"src","AFMediaBar.slnx")))repo=repo.Parent;
        var resources=XDocument.Load(Path.Combine(repo!.FullName,"src","AFMediaBar","Resources","HiFiPanelResources.xaml"));
        XNamespace x="http://schemas.microsoft.com/winfx/2006/xaml";
        var contexts=resources.Descendants().Single(e=>(string?)e.Attribute(x+"Key")=="HiFiContextLyricButton");
        Assert.IsFalse(contexts.Descendants().Any(e=>((string?)e.Attribute(x+"Name"))?.Contains("Underline",StringComparison.OrdinalIgnoreCase)==true));
        var more=resources.Descendants().Single(e=>(string?)e.Attribute(x+"Key")=="HiFiPanelMoreButton");
        Assert.IsTrue(more.Descendants().Any(e=>(string?)e.Attribute("Property")=="FocusVisualStyle"&&
            (string?)e.Attribute("Value")=="{StaticResource HiFiRoundFocusVisual}"));
    }
}