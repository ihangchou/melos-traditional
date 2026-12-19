using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Settings;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class WideCardCoverAndCornersTests
{
    [STATestMethod]
    public void WideCoverFadesToTheAlbumFieldAndOuterCornersStayClearWithoutLyrics()
    {
        if (SystemParameters.HighContrast) Assert.Inconclusive("Artwork fading is intentionally disabled in high contrast.");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(DesktopMusicCardWindow);
        var card = (DesktopMusicCardWindow)RuntimeHelpers.GetUninitializedObject(type);
        void Put(string name, object value) => type.GetField(name,flags)!.SetValue(card,value);
        var art = BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[]{20,30,230,255},4);
        var host = new Grid { Background = new SolidColorBrush(Color.FromRgb(230,30,20)) };
        var c = Color.FromRgb(60,100,140); var field = new LinearGradientBrush(c,c,0);
        var cont = new Grid();
        var glow = new Grid();
        var shadows = Enumerable.Range(0,6).Select(_ => new Border()).ToArray();
        Put("_activeStyle",DesktopCardStyle.FlagshipWidescreen);
        Put("_snapshot",MediaSnapshot.Disconnected with { Artwork = art });
        Put("_lyricsVisible",false);
        Put("WideArtworkContinuationHost",cont);
        Put("WideArtworkStageHost",host);
        Put("WideArtworkImage",new Image { Source = art });
        Put("ColorFieldBaseBrush",field);
        Put("CardContourGlow",glow);
        for(int i=0;i<shadows.Length;i++) Put($"ShadowLayer{i}",shadows[i]);
        type.GetMethod("SyncDesktopArtworkContinuity",flags)!.Invoke(card,null);
        type.GetMethod("ApplyBackgroundMaterial",flags)!.Invoke(card,[1d]);
        Assert.AreEqual(Visibility.Collapsed,glow.Visibility);
        Assert.IsTrue(shadows.All(s=>s.Visibility==Visibility.Collapsed));
        Assert.AreEqual(Visibility.Collapsed,cont.Visibility);
        Assert.IsNotNull(host.OpacityMask);
        var root = new Grid { Background = field, Clip = new RectangleGeometry(new Rect(0,0,320,110),24,24) };
        host.HorizontalAlignment=HorizontalAlignment.Left; host.Width=140;
        root.Children.Add(host); root.Measure(new Size(320,110)); root.Arrange(new Rect(0,0,320,110));
        var render=new RenderTargetBitmap(320,110,96,96,PixelFormats.Pbgra32); render.Render(root);
        byte[] Pixel(int x,int y){var bytes=new byte[4];render.CopyPixels(new Int32Rect(x,y,1,1),bytes,4,0);return bytes;}
        Assert.IsTrue(Pixel(72,55)[2]>220);
        Assert.IsTrue(Pixel(118,55)[2] is >65 and <215);
        Assert.IsTrue(Math.Abs(Pixel(139,55)[2]-Pixel(140,55)[2])<=2);
        foreach(var (x,y) in new[]{(0,0),(319,0),(0,109),(319,109)}) Assert.AreEqual((byte)0,Pixel(x,y)[3]);
    }
}