using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Classes.Services;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;
[TestClass]
public sealed class NativeWordSweepInkTests
{
    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void RenderedNativeWordSweepUsesAlbumInkThroughout(bool light)
    {
        var bg = light ? Color.FromRgb(225,215,216) : Color.FromRgb(28,37,57);
        var seed = light ? Color.FromRgb(83,43,70) : Color.FromRgb(214,224,247);
        var field = PanelColorFieldPolicy.Resolve(null,bg) with {
          IsLightSurface=light, FieldStart=bg, FieldMid=bg, FieldEnd=bg,Orb1Core=bg,Orb2Core=bg,Orb3Core=bg,
          LyricSung=seed, LyricPeak=seed, LyricUnsung=seed, LyricContext=seed };
        var ink = PanelLyricReadability.Resolve(field);
        var stage = new KineticLyricPresenter { NativeWordSweep=true, WrapLongLyrics=true, EditorialWeight=true };
        stage.ConfigurePalette(ink.Sung,ink.Peak,ink.Unsung,Colors.Transparent);
        stage.SetLine("Drunk on something stronger than the drinks in the bar",false);
        var root = new Grid { Background=new SolidColorBrush(bg), Children={stage} };
        var bounds = new Size(385,92);
        root.Measure(bounds);
        root.Arrange(new Rect(bounds));
        root.UpdateLayout();
        Assert.IsTrue(stage.IsWrapped);
        Color[] Samples(DependencyObject x) => x is TextBlock {Foreground:LinearGradientBrush b}
             ? b.GradientStops.Select(g=>g.Color).ToArray()
             : Enumerable.Range(0,VisualTreeHelper.GetChildrenCount(x)).SelectMany(i=>Samples(VisualTreeHelper.GetChild(x,i))).ToArray();
        Color[] All(int progress)
        {
            stage.SetProgress(progress/100d,true,false,0);
            var stops=Samples(stage);
            Assert.IsTrue(stops.Length>4);
            foreach(var stop in stops)
                Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(PanelLyricReadability.Composite(stop,bg),bg)>=4.5,
                    $"Native sweep {progress}%: {stop} on {bg}");
            return stops;
        }
        var waiting=All(0);
        Assert.IsTrue(waiting.All(c=>c==ink.Unsung));
        foreach(int step in new[] {15,49,73,95}) All(step);
        Assert.IsTrue(All(100).All(c=>c==ink.Sung));
        All(52);
        var pixels=new RenderTargetBitmap(385,92,96,96,PixelFormats.Pbgra32);
        pixels.Render(root);
        var bytes=new byte[385*92*4]; pixels.CopyPixels(bytes,385*4,0);
        bool HasStrongGlyph(int from,int to) => Enumerable.Range(from*385,(to-from)*385).Any(i=>
          PanelArtworkPalettePolicy.ContrastRatio(Color.FromRgb(bytes[i*4+2],bytes[i*4+1],bytes[i*4]),bg)>=4.5);
        Assert.IsTrue(HasStrongGlyph(0,34) && HasStrongGlyph(34,83),"Both wrapped rows must actually render with strong ink.");
        if(Environment.GetEnvironmentVariable("MELOS_INK_PREVIEW_DIR") is { } path)
        {
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pixels));
            using var dest=File.Create(Path.Combine(path,light?"light-word-sweep.png":"dark-word-sweep.png"));png.Save(dest);
        }
    }
}