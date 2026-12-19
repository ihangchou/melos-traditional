using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class WideLyricOpticsTests
{
    [STATestMethod]
    public void SharedViewportFeatherClearsTheClippedEdgeWithoutSofteningTheReadingBand()
    {
        var dictionary=(ResourceDictionary)Application.LoadComponent(
            new Uri("/AFMediaBar;component/Resources/HiFiPanelResources.xaml",UriKind.Relative));
        var fade=(LinearGradientBrush)dictionary["BilingualDrumFadeMask"];
        var area=new Size(64,180);
        var viewport=new Grid { OpacityMask=fade };
        var row=new Rectangle { Fill=Brushes.White };
        viewport.Children.Add(row);
        viewport.Measure(area);
        viewport.Arrange(new Rect(area));
        viewport.UpdateLayout();
        var image=new RenderTargetBitmap(64,180,96,96,PixelFormats.Pbgra32);
        image.Render(viewport);
        var pixels=new byte[64*180*4];
        image.CopyPixels(pixels,64*4,0);
        int Alpha(int y) => pixels[(y*64+32)*4+3];
        Assert.IsTrue(Alpha(0)<45 && Alpha(179)<45);
        Assert.IsTrue(Alpha(5)>Alpha(0) && Alpha(174)>Alpha(179));
        Assert.AreEqual(255,Alpha(90));
        Assert.IsNull(row.Effect);
        var title=new TextBlock { Style=(Style)dictionary["HiFiTrackTitleText"] };
        var artist=new TextBlock { Style=(Style)dictionary["HiFiTrackArtistText"] };
        Assert.AreEqual(FontWeights.Bold,title.FontWeight);
        Assert.AreEqual(FontWeights.SemiBold,artist.FontWeight);
        Assert.AreEqual(11.8,artist.FontSize,.001);
    }
    [TestMethod]
    public void IncomingLineKeepsItsScreenPositionAndRapidPhrasesShortenTheGlide()
    {
        Assert.AreEqual(44d,DesktopMusicCardWindow.ResolveWideAutoGlide(210,173,7));
        Assert.AreEqual(240d,DesktopMusicCardWindow.ResolveWideAutoGlide(280,40,0));
        Assert.AreEqual(0d,DesktopMusicCardWindow.ResolveWideAutoGlide(90,110,0));
        Assert.AreEqual(0d,DesktopMusicCardWindow.ResolveWideAutoGlide(double.NaN,110,0));
        Assert.IsTrue(DesktopMusicCardWindow.WideAutoGlideDuration(55,2)>DesktopMusicCardWindow.WideAutoGlideDuration(20,2));
        Assert.IsTrue(DesktopMusicCardWindow.WideAutoGlideDuration(55,.3)<DesktopMusicCardWindow.WideAutoGlideDuration(55,2));
    }

    [TestMethod]
    public void SettlingKeepsBothAdjacentLinesAndOuterInkStable()
    {
        Assert.AreEqual(1d,DesktopMusicCardWindow.WideContextInk(0,true,false,false,false));
        Assert.AreEqual(1d,DesktopMusicCardWindow.WideContextInk(4,true,true,false,false));
        Assert.IsTrue(DesktopMusicCardWindow.WideContextInk(1,true,false,false,false)>
            DesktopMusicCardWindow.WideContextInk(3,true,false,false,false));
                Assert.AreEqual(73.5d,DesktopMusicCardWindow.WideRestAnchor(180,133,48.5,1.5));
        Assert.AreEqual(74d,DesktopMusicCardWindow.WideRestAnchor(180,166,65.5,1.5));
        Assert.IsTrue(double.IsNaN(DesktopMusicCardWindow.WideRestAnchor(0,160,45,0)));
    }

    [STATestMethod]
    public void MeasuredStackMatchesRealWpfRestingAnchorForShortAndWrappedContent()
    {
        var area=new Size(340,188);
        foreach(double activeHeight in new[]{28d,54d,70d})
        {
            var viewport=new Grid();
            var stack=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
            var previous=new Border {Height=18,Margin=new Thickness(0,0,0,9)};
            var active=new Border {Height=activeHeight,Margin=new Thickness(0,1.5,0,1.5)};
            var next=new Border {Height=18,Margin=new Thickness(0,9,0,0)};
            viewport.Children.Add(stack);
            stack.Children.Add(previous);stack.Children.Add(active);stack.Children.Add(next);
            stack.Measure(new Size(area.Width,double.PositiveInfinity));
            var predicted=DesktopMusicCardWindow.WideRestAnchor(area.Height,stack.DesiredSize.Height,
                previous.DesiredSize.Height,active.Margin.Top);
            viewport.Measure(area);viewport.Arrange(new Rect(area));viewport.UpdateLayout();
            var actual=active.TranslatePoint(new Point(0,0),viewport).Y;
            Assert.AreEqual(actual,predicted,.02);
        }
    }
}