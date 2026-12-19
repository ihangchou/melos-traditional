using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass] public class NativeSeekCueTests
{
    [STATestMethod]
    public void SeekPreviewUsesOnlyOneCompactRoundMarker()
    {
        var cue=new PanelCueScale {Foreground=Brushes.White,Fraction=.5};
        cue.Measure(new Size(200,14));cue.Arrange(new Rect(0,0,200,14));cue.UpdateLayout();
        var b=new RenderTargetBitmap(200,14,96,96,PixelFormats.Pbgra32);b.Render(cue);
        var pixels=new byte[200*14*4];b.CopyPixels(pixels,800,0);
        var columns=new HashSet<int>();
        for(int y=0;y<14;y++)for(int x=0;x<200;x++)if(pixels[(y*200+x)*4+3]>16)columns.Add(x);
        Assert.IsTrue(columns.Count>=4 && columns.Count<=8);
                Assert.IsTrue(columns.All(x=>Math.Abs(x-100)<=4));
        var dragCue=new PanelCueScale {Foreground=Brushes.White,Fraction=.5,IsScrubbing=true}; dragCue.Measure(new Size(200,14));dragCue.Arrange(new Rect(0,0,200,14));dragCue.UpdateLayout();
        var large=new RenderTargetBitmap(200,14,96,96,PixelFormats.Pbgra32);large.Render(dragCue);large.CopyPixels(pixels,800,0);
        var grown=new HashSet<int>();
        for(int y=0;y<14;y++)for(int x=0;x<200;x++)if(pixels[(y*200+x)*4+3]>16)grown.Add(x);
        Assert.IsTrue(grown.Count>columns.Count && grown.Count<=10,$"Hover {columns.Count}, drag {grown.Count}");
        Assert.AreEqual(7d,3.6*GlassSliderMotion.NativeRailScale(true,true,true),.001);
        Assert.AreEqual(1d,GlassSliderMotion.NativeRailScale(true,false,false));
    }
}