using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public class BilingualTextAntialiasingTests
{
    private const string English = "Evening light softly crossed the still river and faded between the trees.";
    private const string Chinese = "\u7e41\u9ad4\u4e2d\u6587\u7684\u7b46\u756b\u5728\u665a\u98a8\u4e2d\u4f9d\u7136\u6e05\u6670\u53ef\u8b80\u3002";

    [STATestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2.0625)]
    public void StaticAndWrappedTextHaveAntialiasedEdges(double dpi)
    {
        foreach (var (language, font, text) in new[] {
            ("en-GB", "Segoe UI", English), ("zh-TW", "Microsoft JhengHei UI", Chinese)
        })
        {
            foreach (bool wrap in new[] { false, true })
            {
                var block = new TextBlock
                {
                    Text = wrap ? text : text[..7], FontFamily = new FontFamily(font), FontSize = 17,
                    HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Center,
                    Language = XmlLanguage.GetLanguage(language), Foreground = Brushes.White, TextAlignment = TextAlignment.Center,
                    TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap
                };
                var outline = new EditorialTextOutlineOverlay { Source = block, Ink = Brushes.White };
                var host = new Grid { Children = {block, outline} };
                var (partial, solid, inkTop, inkBottom) = Rasterize(host, dpi, 112, 102);
                // Thin bundled Han glyphs can cover fewer whole pixels at 96 DPI.
                // Require visibly solid ink in addition to a substantial anti-aliased edge.
                Assert.IsTrue(partial > 30 && solid > 8, $"{language}; DPI {dpi}; wrap {wrap}; {partial}/{solid}");
                Assert.AreEqual(TextRenderingMode.Grayscale, TextOptions.GetTextRenderingMode(block));
                if (wrap)
                {
                    Assert.IsTrue(EditorialTextOutlineOverlay.NeedsNativeWrap(block, dpi));
                    Assert.AreEqual(TextHintingMode.Fixed, TextOptions.GetTextHintingMode(block));
                    Assert.IsNull(block.OpacityMask, "Native wrapped text must not be masked by the vector overlay.");
                }
                else
                {
                    // The centred source must not jump to the top of a tall row.
                    var middle = (inkTop + inkBottom) / 2.0;
                    Assert.IsTrue(Math.Abs(middle - 51*dpi) < 8*dpi, $"{language}; DPI {dpi}; y={middle}");
                }
            }
        }
    }

    [STATestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2.0625)]
    public void AnimatedWrappedLyricsKeepLocalFontAndAntialiasing(double dpi)
    {
        foreach (var (language, font, text) in new[] {
            ("en-GB", "Segoe UI", English), ("zh-TW", "Microsoft JhengHei UI", Chinese)
        })
        {
            var lyric = new KineticLyricPresenter
            {
                WrapLongLyrics = true, EditorialWeight = true, LyricFontFamily = new FontFamily(font),
                Language = XmlLanguage.GetLanguage(language)
            };
            var root = new Grid {Children = {lyric} };
            VisualTreeHelper.SetRootDpi(root, new DpiScale(dpi, dpi));
            lyric.SetLine(text, false);
            var (partial, solid, _, _) = Rasterize(root, dpi, 135, 114);
            Assert.IsTrue(lyric.IsWrapped, $"{language}; DPI {dpi}");
            Assert.IsTrue(partial > 30 && solid > 20, $"{language}; DPI {dpi}; {partial}/{solid}");
            var runs = Descendants(lyric).OfType<TextBlock>().ToArray();
            Assert.IsTrue(runs.Length > 1);
            Assert.IsTrue(runs.All(run => run.Language.IetfLanguageTag == language.ToLowerInvariant() &&
                TextOptions.GetTextRenderingMode(run) == TextRenderingMode.Grayscale));
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject node)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static (int Partial, int Solid, int Top, int Bottom) Rasterize(FrameworkElement source, double dpi, int width, int height)
    {
        VisualTreeHelper.SetRootDpi(source, new DpiScale(dpi, dpi));
        source.Measure(new Size(width,height));
        source.Arrange(new Rect(0,0,width,height));
        source.UpdateLayout();
        int pw = (int)Math.Ceiling(width*dpi), ph = (int)Math.Ceiling(height*dpi);
        var bitmap = new RenderTargetBitmap(pw,ph,96*dpi,96*dpi,PixelFormats.Pbgra32);
        bitmap.Render(source);
        var pixels = new byte[pw*ph*4];
        bitmap.CopyPixels(pixels,pw*4,0);
        int partial=0, solid=0, top=ph, bottom=0;
        for (int i=3; i < pixels.Length; i+=4)
        {
            byte alpha = pixels[i];
            if (alpha > 12 && alpha < 235) partial++;
            if (alpha >= 235) solid++;
            if (alpha > 32)
            {
                int y=i/(pw*4);
                top=Math.Min(top,y);
                bottom=Math.Max(bottom,y);
            }
        }
        return (partial, solid, top, bottom);
    }
}