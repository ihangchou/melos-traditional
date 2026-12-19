using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass] public class EditorialCjkOutlineTests
{
    [STATestMethod]
    public void CjkSubtitlesUseAntialiasedVectorOutlinesAndRetainTheText()
    {
        foreach(var (line,family,lang) in new[]{
            ("\u7e41\u9ad4\u4e2d\u6587\u7684\u5b57\u9ad4\u5fc5\u9808\u6e05\u695a\u53ef\u8b80","Microsoft JhengHei UI","zh-TW"),
            ("\u6700\u521d\u306e\u6b4c\u8a5e\u3092\u8074\u304f\u3068\u304d","Yu Gothic UI","ja-JP"),
            ("\ud55c\uad6d\uc5b4 \uac00\uc0ac\uac00 \uc798 \ubcf4\uc774\ub3c4\ub85d","Malgun Gothic","ko-KR")})
        {
            var source=new TextBlock{Text=line,FontFamily=new FontFamily(family),Language=XmlLanguage.GetLanguage(lang),
                FontSize=13,FontWeight=FontWeights.Medium,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White};
            var overlay=new EditorialTextOutlineOverlay{Source=source,Ink=Brushes.White};
            var root=new Grid{Children={source,overlay}};
            root.Measure(new Size(85,80));root.Arrange(new Rect(0,0,85,80));root.UpdateLayout();
            var geometry=EditorialTextOutlineOverlay.BuildOutline(source,1.25);
            Assert.IsFalse(geometry.IsEmpty(),lang);
            Assert.IsTrue(geometry.Bounds.Height>15,lang);
            Assert.AreEqual(line,source.Text);
            var bmp=new RenderTargetBitmap(107,100,120,120,PixelFormats.Pbgra32);bmp.Render(root);
            var pixels=new byte[107*100*4];bmp.CopyPixels(pixels,107*4,0);
            Assert.IsTrue(Enumerable.Range(0,pixels.Length/4).Any(i=>pixels[i*4+3]>10&&pixels[i*4+3]<240),lang);
        }
    }
}