using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using AFMediaBar.Classes.Services;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class WideReadingTitleInkTests
{
    [STATestMethod]
    public void RealVisibleTitleAndArtistFollowTheAlbumWhenSwitchingFromLightToDark()
    {
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        XNamespace x="http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace w="http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while(repo is not null && !File.Exists(Path.Combine(repo.FullName,"src","AFMediaBar.slnx"))) repo=repo.Parent;
        var actual = XDocument.Load(Path.Combine(repo!.FullName,"src","AFMediaBar","Views","Windows","DesktopMusicCardWindow.xaml"));
        var group = new XElement(actual.Descendants().Single(e=>(string?)e.Attribute(x+"Name")=="WideReadingCredits"));
        group.SetAttributeValue("Visibility","Visible");
        foreach(var element in group.Descendants())
            foreach(var attr in element.Attributes().Where(a=>a.Name.LocalName.StartsWith("HoverTitleMarquee.")).ToArray()) attr.Remove();

        var root=(Grid)XamlReader.Parse(new XElement(w+"Grid",new XAttribute(XNamespace.Xmlns+"x",x.NamespaceName),new XElement(w+"Grid.Resources",new XElement(w+"ResourceDictionary",new XAttribute("Source","pack://application:,,,/AFMediaBar;component/Resources/HiFiPanelResources.xaml"))),
            new XElement(w+"TextBlock",new XAttribute(x+"Name","WideTitleText"),new XAttribute("Text","Daylight"),new XAttribute("Visibility","Collapsed")),
            new XElement(w+"TextBlock",new XAttribute(x+"Name","WideArtistText"),new XAttribute("Text","Taylor Swift"),new XAttribute("Visibility","Collapsed")),
            group).ToString());
        var card=(DesktopMusicCardWindow)RuntimeHelpers.GetUninitializedObject(typeof(DesktopMusicCardWindow));
        void Inject(string name, object element) => typeof(DesktopMusicCardWindow).GetField(name,members)!.SetValue(card,element);
        Inject("WideTitleText",root.FindName("WideTitleText"));Inject("WideArtistText",root.FindName("WideArtistText"));
        Inject("WideSourceScrim",new Border());Inject("WideJacketCaptionScrim",new Border());Inject("WideSourceNameText",new TextBlock());
        var title=(TextBlock)root.FindName("WideReadingTitle");
        var artist=(TextBlock)root.FindName("WideReadingArtist");
        foreach(bool light in new[] {true,false,true})
        {
            var bg=light? Color.FromRgb(225,215,218):Color.FromRgb(25,37,59);
            var field=PanelColorFieldPolicy.Resolve(null,bg) with {
                IsLightSurface=light,FieldStart=bg,FieldEnd=bg,
                LyricSung=light?Color.FromRgb(82,34,65):Colors.White };
            typeof(DesktopMusicCardWindow).GetMethod("ApplyWideAlbumJacket",members)!.Invoke(card,[true,field]);
            var caption = ((Border)typeof(DesktopMusicCardWindow).GetField("WideJacketCaptionScrim",members)!.GetValue(card)!);
            var bottomShade = (LinearGradientBrush)caption.Background;
            Assert.AreEqual(109d,caption.Height);
            Assert.AreEqual(6,bottomShade.GradientStops.Count);
            Assert.AreEqual((byte)0,bottomShade.GradientStops[0].Color.A);
            Assert.AreEqual((byte)230,bottomShade.GradientStops[^1].Color.A);
            var header = (Border)typeof(DesktopMusicCardWindow).GetField("WideSourceScrim",members)!.GetValue(card)!;
            Assert.AreEqual(Colors.Transparent,((SolidColorBrush)header.Background).Color);
            root.Background=new SolidColorBrush(bg);
            var extent=new Size(360,86);root.Measure(extent);root.Arrange(new Rect(extent));root.UpdateLayout();
            Assert.AreEqual("Daylight",title.Text);
            Assert.AreEqual("Taylor Swift",artist.Text);
            foreach(var label in new[] {title,artist})
            {
                var ink=((SolidColorBrush)label.Foreground).Color;
                Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(ink,bg)>=4.5);
                Assert.AreEqual(light,ink.R<128);
            }
            if(Environment.GetEnvironmentVariable("MELOS_TITLE_PREVIEW_DIR") is { } path)
            {
                var pixels=new RenderTargetBitmap(360,86,96,96,PixelFormats.Pbgra32);pixels.Render(root);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pixels));
                using var dest=File.Create(Path.Combine(path, light?"title-on-light.png":"title-on-dark.png"));png.Save(dest);
            }
        }
    }
}