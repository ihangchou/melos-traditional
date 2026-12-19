using System.Windows.Media;
using System.Xml.Linq;
using AFMediaBar.Classes.Services;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class PlayerDeckVisualParityTests
{
    [TestMethod]
    public void DesktopAndTaskbarUseTheSameProgressTemplateAndRailHeight()
    {
        var repo=new DirectoryInfo(AppContext.BaseDirectory);
        while(repo is not null&&!File.Exists(Path.Combine(repo.FullName,"src","AFMediaBar.slnx")))repo=repo.Parent;
        Assert.IsNotNull(repo);
        var views=Path.Combine(repo.FullName,"src","AFMediaBar","Views","Windows");
        XNamespace x="http://schemas.microsoft.com/winfx/2006/xaml";
        XElement Read(string file,string slider) => XDocument.Load(Path.Combine(views,file)).Descendants()
            .Single(e => (string?)e.Attribute(x+"Name")==slider);
        var desktop=Read("DesktopMusicCardWindow.xaml","WideProgressSlider");
        var taskbar=Read("TaskbarFullPanelWindow.xaml","ProgressSlider");
        Assert.AreEqual("{StaticResource HiFiEdgeProgressSlider}",(string?)desktop.Attribute("Style"));
        Assert.AreEqual((string?)taskbar.Attribute("Style"),(string?)desktop.Attribute("Style"));
        Assert.AreEqual((string?)taskbar.Attribute("Height"),(string?)desktop.Attribute("Height"));
    }

    [TestMethod]
    public void SharedFavoritePreservesProviderAndSolidProgressKeepsTheSurfacePalette()
    {
        var field=PanelColorFieldPolicy.BuildFromColor(Color.FromRgb(24,42,64),null,false,true);
        Assert.AreEqual(field.DockInkStrong,PlayerDeckVisualPolicy.FavoriteInk(field,true,true));
        Assert.AreEqual(field.HeartActive,PlayerDeckVisualPolicy.FavoriteInk(field,false,true));
        Assert.AreEqual(field.DockInk,PlayerDeckVisualPolicy.FavoriteInk(field,true,false));
        var solids=new Dictionary<string,Color>();
        var gradients=new Dictionary<string,Color[]>();
        PlayerDeckVisualPolicy.ApplyEdgeProgress(field,field.ProgressTip,field.ProgressTail,false,false,true,
            (k,v)=>solids.Add(k,v),(k,v)=>gradients.Add(k,v));
        Assert.AreEqual(field.ProgressTrack,solids["HiFiEdgeTrackBrush"]);
        CollectionAssert.AreEqual(new[]{field.ProgressTail,field.ProgressTip,field.ProgressTip},gradients["HiFiEdgeProgressFill"]);
        Assert.AreEqual(3,gradients["HiFiEdgeThumbHaloBrush"].Length);
    }
}