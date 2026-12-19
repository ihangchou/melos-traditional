using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Xml.Linq;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class WideAdaptiveContextTests
{
    [TestMethod]
    public void UsesSpareHeightAndKeepsNeighbouringLinesContiguous()
    {
        double[] mono=[25,25,25], dual=[43,43,43];
        Assert.AreEqual((2,3),DesktopMusicCardWindow.FitWideContext(225,74,mono,mono));
        Assert.AreEqual((0,1),DesktopMusicCardWindow.FitWideContext(225,162,dual,dual));
        Assert.AreEqual((0,2),DesktopMusicCardWindow.FitWideContext(170,90,[90,20],mono));
        Assert.AreEqual((0,0),DesktopMusicCardWindow.FitWideContext(100,118,mono,mono));
    }

    [STATestMethod]
    public void ActualTitleViewportReachesTheSameRightEdgeAsTheCoverHost()
    {
        XNamespace x="http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace w="http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var repo=new DirectoryInfo(AppContext.BaseDirectory);
        while(repo is not null&&!File.Exists(Path.Combine(repo.FullName,"src","AFMediaBar.slnx")))repo=repo.Parent;
        var actual=XDocument.Load(Path.Combine(repo!.FullName,"src","AFMediaBar","Views","Windows","DesktopMusicCardWindow.xaml"));
        var group=new XElement(actual.Descendants().Single(e=>(string?)e.Attribute(x+"Name")=="WideReadingCredits"));
        group.SetAttributeValue("Visibility","Visible");
        foreach(var element in group.Descendants())
            foreach(var attr in element.Attributes().Where(a=>a.Name.LocalName.StartsWith("HoverTitleMarquee.")).ToArray())attr.Remove();
        var cover=new XElement(w+"Grid",new XAttribute(x+"Name","Cover"));
        var root=(Grid)XamlReader.Parse(new XElement(w+"Grid",new XAttribute(XNamespace.Xmlns+"x",x.NamespaceName),new XElement(w+"Grid.Resources",new XElement(w+"ResourceDictionary",new XAttribute("Source","pack://application:,,,/AFMediaBar;component/Resources/HiFiPanelResources.xaml"))),cover,group).ToString());
        var viewport=(Canvas)root.FindName("WideReadingTitleViewport");
        var host=(Grid)root.FindName("Cover");
        foreach(double width in new[]{190d,239d,320d})
        {
            var size=new Size(width,272);root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
            var right=viewport.TranslatePoint(new Point(viewport.ActualWidth,0),root).X;
            Assert.AreEqual(host.ActualWidth,right,0.01);
            var fade=(LinearGradientBrush)viewport.OpacityMask;
            Assert.AreEqual(1d,fade.GradientStops[^1].Offset);
            Assert.AreEqual((byte)0,fade.GradientStops[^1].Color.A);
        }
    }

    [TestMethod]
    public void ReferenceCardKeepsBrowsingAndPreviewAtFullInk()
    {
        for(int distance=1;distance<5;distance++)
        {
            Assert.AreEqual(1d,DesktopMusicCardWindow.WideContextInk(distance,false,true,false,false));
            Assert.AreEqual(1d,DesktopMusicCardWindow.WideContextInk(distance,true,false,true,false));
            Assert.AreEqual(1d,DesktopMusicCardWindow.WideContextInk(distance,false,false,false,true));
        }
        Assert.IsTrue(DesktopMusicCardWindow.WideContextInk(4,false,false,false,false) <
            DesktopMusicCardWindow.WideContextInk(1,false,false,false,false));
    }
}