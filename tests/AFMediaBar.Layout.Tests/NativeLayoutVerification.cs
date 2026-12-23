using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Layout;
using AFMediaBar.Classes.Services.Audio;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Classes.Services.QQMusic;
using AFMediaBar.Classes.Settings;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass, DoNotParallelize]
public sealed class NativeLayoutVerification
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static BitmapSource Cover(string mode)
    {
        Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            string[] tone = mode == "aizo" ? ["#0b101e","#263454","#b67479","#f6b5a5","#242030"] :
                            mode == "lover" ? ["#192244","#805ba1","#dc99ae","#ffdfa8","#443261"] :
                                              ["#060e25","#242b5c","#7c5d81","#fae6af","#161d3d"];
            var body = new LinearGradientBrush(C(tone[0]), C(tone[2]), new Point(0,0),new Point(0.86,1));
            body.GradientStops.Add(new GradientStop(C(tone[1]), .53));
            dc.DrawRectangle(body,null,new Rect(0,0,700,700));
            var bloom = new RadialGradientBrush(C(tone[3]),Color.FromArgb(0,C(tone[3]).R,C(tone[3]).G,C(tone[3]).B)) { RadiusX = .5, RadiusY = .5 };
            dc.DrawEllipse(bloom,null,new Point(526,211),138,138);
            for (int layer=0; layer<5; layer++)
            {
                var f = new PathFigure { StartPoint = new Point(0,427+layer*22), IsClosed = true };
                f.Segments.Add(new BezierSegment(new Point(182,305+layer*20),new Point(206,558+layer*12),new Point(391,451+layer*22), true));
                f.Segments.Add(new BezierSegment(new Point(510,386+layer*22),new Point(570,367+layer*22),new Point(700,460+layer*20), true));
                f.Segments.Add(new LineSegment(new Point(700,700),true)); f.Segments.Add(new LineSegment(new Point(0,700),true));
                var ink = C(tone[4]); ink.A=(byte)(100+layer*29);
                dc.DrawGeometry(new SolidColorBrush(ink),null,new PathGeometry([f]));
            }
        }
        var image=new RenderTargetBitmap(700,700,96,96,PixelFormats.Pbgra32);
        image.Render(v); image.Freeze(); return image;
    }

    private static LyricDocument Lyrics(string mode)
    {
        (string, string?)[] samples = mode switch
        {
            "aizo" => [
                ("雨のあと　街が光る", "Ame no ato, machi ga hikaru"),
                ("静かな夜を歩いてゆこう", "Shizuka na yoru o aruite yukou"),
                ("風が窓をそっと叩く", "Kaze ga mado o sotto tataku"),
                ("遠い灯りが揺れている", "Tooi akari ga yurete iru"),
                ("朝が来るまで待っている", "Asa ga kuru made matte iru")],
            "lover" => [
                ("The porch light is still on", "門廊的燈還亮著"),
                ("We left our coats beside the door", "我們把外套擱在門邊"),
                ("The rain moves softly down the glass", "雨沿著玻璃靜靜滑下"),
                ("The street is quiet after dark", "天黑後，街上很安靜"),
                ("I'll stay until the kettle sings", "我會留下來，等水壺響起")],
            _ => [
                ("今晚嘅風好靜", "gam1 maan5 ge3 fung1 hou2 zing6"),
                ("街燈照住條路", "gaai1 dang1 ziu3 zyu6 tiu4 lou6"),
                ("我哋慢慢行返去", "ngo5 dei6 maan6 maan6 haang4 faan1 heoi3"),
                ("轉個彎就到屋企", "zyun2 go3 waan1 zau3 dou3 uk1 kei2"),
                ("聽埋呢首歌先", "teng1 maai4 ni1 sau2 go1 sin1")],
        };
        var lines = samples.Select((x,i)=> new LyricLine(22+8*i,30+8*i,x.Item1) {
             Translation = mode=="lover" ? x.Item2 : null,
             Romanization = mode!="lover" ? x.Item2 : null,
        }).ToArray();
        return new LyricDocument(lines,LyricsSyncType.LineSynced,"original demo text");
    }

    [STATestMethod]
    public void CaptureNativeWindows()
    {
        var dir=Environment.GetEnvironmentVariable("MELOS_NATIVE_DEMO"); if (string.IsNullOrWhiteSpace(dir)) { Assert.Inconclusive("Optional native capture."); return; }
        var app=new AFMediaBar.App(); app.InitializeComponent();
        using var catalog=new MediaSessionCatalog();
        var selection=new MediaSessionSelectionService(catalog);
        using var media=new MediaSessionService(catalog,selection,new MediaSnapshotBuilder(new LyricsService()),[],
            new MediaSourceActivationService(new MediaSourceProcessResolver()));
        using var favourite=new QQMusicFavoriteService(media,app.Dispatcher);
        var appearance=new WindowAppearanceService(new NativeWindowBackdropAdapter(),new AppIconService());
        foreach (var (style, mode, title, artist, filename) in new[] {
           (DesktopCardStyle.FlagshipWidescreen,"night","夜機","陳慧嫻","widescreen-priscilla-chan"),
           (DesktopCardStyle.MinimalLyricBar,"aizo","AIZO","King Gnu","stripe-king-gnu"),
           (DesktopCardStyle.PortraitVinyl,"lover","Lover","Taylor Swift","desktop-card-taylor-swift"),
           (DesktopCardStyle.SquareSleeve,"night","夜機","陳慧嫻","square-sleeve-priscilla-chan"),
           (DesktopCardStyle.FlagshipWidescreen,"aizo","AIZO","King Gnu","widescreen-king-gnu"),
           (DesktopCardStyle.LandscapeVinyl,"lover","Lover","Taylor Swift","landscape-vinyl-taylor-swift"),
        }) {
            var card=new DesktopMusicCardWindow(media,null!,appearance,favourite);
            var t=typeof(DesktopMusicCardWindow);
            const double scale=1.0;
            t.GetMethod("ApplyStyleAndScaleGeometry",Private)!.Invoke(card,[style,scale,true,false,false]);
            var snap=MediaSnapshot.Disconnected with {
                IsConnected=true, IsPlaying=true, CanSeek=true, CanPlayPause=true, CanSkipPrevious=true, CanSkipNext=true,
                Title=title, Artist=artist, Artwork=Cover(mode), SourceName="Melos Demo", SourceId="melos-demo-fixture",
                Duration=219, Position=40.5, TimelineUpdatedAt=DateTimeOffset.UtcNow,
                Lyrics=new LyricsResult("demo",Lyrics(mode))
            };
            t.GetMethod("ApplySnapshot",Private)!.Invoke(card,[snap]);
            var spec=DesktopCardLayoutPolicy.Resolve(style,scale,true);
            var root=(FrameworkElement)card.Content;
            var size=new Size(spec.WindowWidth,spec.WindowHeight);
            root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
            t.GetMethod("UpdateTimingAndLyrics",Private)!.Invoke(card,[true]);
            root.UpdateLayout();
            var image=new RenderTargetBitmap((int)Math.Ceiling(size.Width*2),(int)Math.Ceiling(size.Height*2),192,192,PixelFormats.Pbgra32);
            image.Render(root);
            var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
            using var stream=File.Create(Path.Combine(dir,filename+".png")); png.Save(stream);
        }
    }
}
