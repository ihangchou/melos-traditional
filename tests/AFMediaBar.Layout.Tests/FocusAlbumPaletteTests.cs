using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Utils;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class FocusAlbumPaletteTests
{
    [TestMethod]
    public async Task Bug673_UnscaledDecodedCoverCanBePrintedOnAnotherThread()
    {
        var source = BitmapSource.Create(640, 640, 96, 96, PixelFormats.Bgra32, null, new byte[640 * 640 * 4], 640 * 4);
        var data = FocusLyricsWindow.EncodeSleeve(source);
        using var stream = new System.IO.MemoryStream(Convert.FromBase64String(data[(data.IndexOf(',') + 1)..]));
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        frame.Freeze();
        var print = await Task.Factory.StartNew(() => FocusLyricsWindow.EncodeSleeve(frame),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        StringAssert.StartsWith(print, "data:image/jpeg;base64,");
    }

    [STATestMethod]
    public void SharedAlbumFieldIsDistinctAndReadable()
    {
        var input = Environment.GetEnvironmentVariable("MELOS_FIELD_FIXTURE_IMAGE");
        var output = Environment.GetEnvironmentVariable("MELOS_FIELD_FIXTURE_OUTPUT");
        BitmapSource image;
        if (File.Exists(input)) image = new BitmapImage(new Uri(input!, UriKind.Absolute));
        else
        {
            byte[] pixels = new byte[24*24*4];
            for (int i=0; i<pixels.Length; i+=4)
            {
                var c = i < pixels.Length / 3 ? Colors.SandyBrown :
                    i < pixels.Length * 2 / 3 ? Colors.DarkRed : Colors.MidnightBlue;
                pixels[i]=c.B; pixels[i+1]=c.G; pixels[i+2]=c.R; pixels[i+3]=255;
            }
            image=BitmapSource.Create(24,24,96,96,PixelFormats.Bgra32,null,pixels,24*4);
        }
        var palette=FocusLyricsWindow.BuildFullScreenAlbumPalette(image);
        Assert.AreEqual(8,palette.Length);
        Assert.IsTrue(palette.Take(6).Distinct().Count()>=3);
        var field=PanelColorFieldPolicy.ResolveSharedAlbumAppearance(image,BitmapHelper.UseAlbumArtAsAccentColor).Field;
        string Html(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        string[] expected=[Html(field.FieldStart),Html(field.FieldMid),Html(field.FieldEnd),
            Html(field.Orb1Core),Html(field.Orb2Core),Html(field.Orb3Core),Html(field.LyricSung),Html(field.DockInkStrong)];
        CollectionAssert.AreEqual(expected,palette);
        Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(field.LyricSung,field.FieldMid)>=4.5);
        if (output is not null) File.WriteAllText(output,JsonSerializer.Serialize(palette));
    }
}