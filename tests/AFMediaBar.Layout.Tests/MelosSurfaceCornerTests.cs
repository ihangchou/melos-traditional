using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Classes.Settings;
using AFMediaBar.Classes.Services.Layout;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class MelosSurfaceCornerTests
{
    [STATestMethod]
    public void ArtworkClipRimAndResizeOverlayShareThePanelRadius()
    {
        var x = new DirectoryInfo(AppContext.BaseDirectory);
        while(x is not null && !File.Exists(Path.Combine(x.FullName,"src","AFMediaBar.slnx"))) x=x.Parent;
        XNamespace n="http://schemas.microsoft.com/winfx/2006/xaml";
        var doc=XDocument.Load(Path.Combine(x!.FullName,"src","AFMediaBar","Views","Windows","TaskbarFullPanelWindow.xaml"));
        XElement Find(string name)=>doc.Descendants().Single(e=>(string?)e.Attribute(n+"Name")==name);
        var radius=(double)Find("SleeveSurface").Attribute("CornerRadius")!;
        Assert.AreEqual(24d,radius);
        Assert.AreEqual(radius,(double)Find("CardClipGeometry").Attribute("RadiusX")!);
        Assert.AreEqual(radius,(double)Find("CardClipGeometry").Attribute("RadiusY")!);
        Assert.AreEqual(radius,(double)Find("CardInnerRim").Attribute("CornerRadius")!);
        Assert.AreEqual(radius,(double)Find("PanelResizeOpticalOuterHalo").Attribute("CornerRadius")!);
        foreach(var scale in new[]{1d,1.25,1.5})
        {
            var v = new DrawingVisual();
            using(var context=v.RenderOpen()) context.DrawRoundedRectangle(Brushes.White,null,new Rect(0,0,160,92),radius,radius);
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(160*scale),(int)Math.Ceiling(92*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            bitmap.Render(v);
            var data=new byte[bitmap.PixelWidth*bitmap.PixelHeight*4];bitmap.CopyPixels(data,bitmap.PixelWidth*4,0);
            Assert.AreEqual(0,data[3],"Outside corner must stay transparent.");
            Assert.IsTrue(data.Where((_,i)=>i%4==3).Any(a=>a>0 && a<255),"Curve must have anti-aliased edge pixels.");
        }
    }
}