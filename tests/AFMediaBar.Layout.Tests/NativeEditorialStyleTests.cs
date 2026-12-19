using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Components;
using AFMediaBar.Classes.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class NativeEditorialStyleTests
{
    [STATestMethod]
    public void EdgeContinuationPreservesLocalEdgeColour()
    {
        const int n=72; byte[] data=new byte[n*n*4];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){int p=(y*n+x)*4;data[p]=(byte)(y<n/2?25:220);data[p+1]=65;data[p+2]=(byte)(y<n/2?225:25);data[p+3]=255;}
        var src=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,data,n*4);
        var result=ArtworkEdgeContinuation.Create(src);int w=result.PixelWidth,h=result.PixelHeight;byte[] dst=new byte[w*h*4];result.CopyPixels(dst,w*4,0);
        int seam=(int)Math.Round((1-ArtworkEdgeContinuation.Start)/(ArtworkEdgeContinuation.End-ArtworkEdgeContinuation.Start)*(w-1));
        int top=(h/5*w+seam)*4,bottom=(h*4/5*w+seam)*4;
        Assert.AreEqual((byte)255,dst[3]);Assert.AreEqual((byte)0,dst[(w-1)*4+3]);
        Assert.IsTrue(dst[top+3]>0 && dst[top+3]<80 && dst[bottom+3]==dst[top+3]);
        Assert.IsTrue(dst[top+2]>dst[top] && dst[bottom]>dst[bottom+2]);
        Assert.IsTrue(dst[(h/2*w+seam-20)*4+3]>dst[(h/2*w+seam)*4+3]);
    }
    [STATestMethod]
    public void LightAndDarkCoverContinuityNeverBakesABlackBottomPatch()
    {
        const int n=72;
        foreach(var color in new[]{Color.FromRgb(249,218,223),Color.FromRgb(41,30,57)})
        {
            byte[] pixels=new byte[n*n*4];
            for(int p=0;p<pixels.Length;p+=4){pixels[p]=color.B;pixels[p+1]=color.G;pixels[p+2]=color.R;pixels[p+3]=255;}
            var src=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);
            var raw=ArtworkEdgeContinuation.Create(src,includeMask:false);
            int w=raw.PixelWidth,h=raw.PixelHeight;
            byte[] dst=new byte[w*h*4];raw.CopyPixels(dst,w*4,0);
            for(int x=0;x<w;x++)
            {
                int top=x*4,bottom=((h-1)*w+x)*4;
                Assert.AreEqual(color.B,dst[top]);Assert.AreEqual(color.G,dst[top+1]);Assert.AreEqual(color.R,dst[top+2]);
                for(int c=0;c<4;c++) Assert.AreEqual(dst[top+c],dst[bottom+c]);
                Assert.AreEqual((byte)255,dst[bottom+3]);
            }
        }
        var fade=(LinearGradientBrush)ArtworkEdgeContinuation.MakeContinuationMask();
        Assert.AreEqual((byte)255,fade.GradientStops[0].Color.A);
        Assert.AreEqual((byte)0,fade.GradientStops[^1].Color.A);
        Assert.IsTrue(ArtworkEdgeContinuation.AlphaAt(1)>0 && ArtworkEdgeContinuation.AlphaAt(1)<.3);
        Assert.AreEqual(0d,ArtworkEdgeContinuation.AlphaAt(1+24d/224));
        Assert.AreEqual(0d,ArtworkEdgeContinuation.AlphaAt(1+24d/214));
        Assert.AreEqual(1d,ArtworkEdgeContinuation.AlphaAt(.72));
    }
    [STATestMethod]
    public void BoldEditorialLyricRemainsWrappedAndComplete()
    {
        var text="This is a long lyric that should wrap and display each word instead of clipping anything away.";
        var lyric=new LyricLine(2,10,text);
        var stage=new KineticLyricPresenter {WrapLongLyrics=true,EditorialWeight=true,LyricFontFamily=new FontFamily("Segoe UI")};
        var root=new Grid {Children={stage}};stage.SetLine(text,false,lyric);
        var size=new Size(230,175);root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        root.InvalidateMeasure();root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
        Assert.IsTrue(stage.IsWrapped);
        var tokens=new List<TextBlock>();
        void Walk(DependencyObject el){if(el is TextBlock b)tokens.Add(b);else for(int i=0;i<VisualTreeHelper.GetChildrenCount(el);i++)Walk(VisualTreeHelper.GetChild(el,i));}
        Walk(stage);Assert.AreEqual(text,string.Concat(tokens.Select(b=>b.Text.Replace('\u00a0',' '))));
        Assert.IsTrue(tokens.All(b=>b.FontWeight==FontWeights.Bold));
    }
}