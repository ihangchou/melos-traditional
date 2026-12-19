using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass] public class EditorialOutlineTextTests
{
    [STATestMethod]
    public void VectorGlyphEdgesHavePartialAlphaAtFractionalDisplayScale()
    {
        var text=EditorialOutlineText.Wrap(new System.Windows.Controls.TextBlock {Text="Smooth",FontFamily=new FontFamily("Segoe UI"),FontSize=20.5,FontWeight=FontWeights.Bold,Foreground=Brushes.White},1.25);
        text.Measure(new Size(160,32));text.Arrange(new Rect(0,0,160,32));text.UpdateLayout();
        var bmp=new RenderTargetBitmap(200,40,120,120,PixelFormats.Pbgra32);bmp.Render(text);
        var pixels=new byte[200*40*4];bmp.CopyPixels(pixels,800,0);
        Assert.IsTrue(Enumerable.Range(0,pixels.Length/4).Any(i=>pixels[i*4+3]>10&&pixels[i*4+3]<240));
        Assert.IsTrue(Enumerable.Range(0,pixels.Length/4).Any(i=>pixels[i*4+3]>245));
    }
}