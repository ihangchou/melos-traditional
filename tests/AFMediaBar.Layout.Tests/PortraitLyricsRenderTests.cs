using AFMediaBar.Classes.Services.QQMusic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Audio;
using AFMediaBar.Classes.Services.Layout;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Classes.Settings;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public class PortraitLyricsRenderTests
{
    [STATestMethod]
    public void RegionalArtworkProducesDifferentSafeColorsAndMotion()
    {
        var art = FixtureCover();
        var field = PanelColorFieldPolicy.ResolveCardStage(art, Colors.DeepPink, Colors.RoyalBlue, PlayerVisualTheme.Default, false);
        var result = PortraitAlbumFlowPolicy.Build(field, art, Colors.DeepPink, Colors.RoyalBlue);
        Assert.IsTrue(result.Orb1Core.R > result.Orb1Core.B);
        Assert.IsTrue(result.Orb2Core.G > result.Orb2Core.R);
        Assert.IsTrue(result.Orb3Core.B > result.Orb3Core.G);
        foreach (var c in new[]{ result.FieldStart, result.FieldMid, result.FieldEnd, result.Orb1Core, result.Orb2Core, result.Orb3Core })
            Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(Colors.White,c) >= 5.6);
        Assert.AreNotEqual(PortraitAlbumFlowPolicy.Offset(0,0), PortraitAlbumFlowPolicy.Offset(0,8));
        Assert.AreNotEqual(PortraitAlbumFlowPolicy.Offset(1,8), PortraitAlbumFlowPolicy.Offset(2,8));
    }

    private static BitmapSource FixtureCover()
    {
        const int n=32;
        var pixels=new byte[n*n*4];
        for (int y=0;y<n;y++)
        for (int x=0;x<n;x++)
        {
            var c=y<n*.45?Colors.DeepPink:x<n/2?Colors.ForestGreen:Colors.RoyalBlue;
            int i=(y*n+x)*4; pixels[i]=c.B;pixels[i+1]=c.G;pixels[i+2]=c.R;pixels[i+3]=255;
        }
        var bitmap=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);
        bitmap.Freeze(); return bitmap;
    }

    [STATestMethod]
    public void RendersPortraitWithBilingualFixture()
    {
        var dir = Environment.GetEnvironmentVariable("MELOS_PORTRAIT_PREVIEW");
        if (string.IsNullOrEmpty(dir)) Assert.Inconclusive("Opt-in isolated portrait render.");
        var app = new AFMediaBar.App(); app.InitializeComponent();
        using var catalog = new MediaSessionCatalog();
        var selection = new MediaSessionSelectionService(catalog);
        using var service = new MediaSessionService(catalog, selection, new MediaSnapshotBuilder(new LyricsService()),
            [], new MediaSourceActivationService(new MediaSourceProcessResolver()));
        using var favourite = new QQMusicFavoriteService(service, app.Dispatcher);
        var appearance = new WindowAppearanceService(new NativeWindowBackdropAdapter(), new AppIconService());
        var card = new DesktopMusicCardWindow(service, null!, appearance, favourite);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(DesktopMusicCardWindow).GetMethod("ApplyStyleAndScaleGeometry",flags)!.Invoke(card,
            [DesktopCardStyle.PortraitVinyl,1.65,true,false,false]);
        void SetText(string name, string text) => ((TextBlock)card.FindName(name)).Text = text;
        SetText("TitleText","A Long Song Name for Layout");
        SetText("ArtistText","Sample Artist");
        SetText("SourceNameText","Apple Music");
        SetText("PositionText","00:19");
        SetText("DurationText","02:57");
        var coverImage = FixtureCover();
        ((Image)card.FindName("ArtworkImage")).Source = coverImage;
        ((FrameworkElement)card.FindName("ArtworkPlaceholder")).Visibility=Visibility.Collapsed;
        var line = new LyricLine(1,4,"\uc544\uce68 \ud587\uc0b4\uc774 \ucc3d\uac00\ub97c \ube44\ucda9\ub2c8\ub2e4") {
            Translation = "\u6668\u5149\u7167\u9032\u7a97\u908a", Romanization = "achim haetsari changgareul bichumnida"
        };
        var before = new LyricLine(0,1,"The room is still");
        var next = new LyricLine(4,8,"\u6b4c\u3068\u6563\u308c \u6b98\u97ff") { Romanization = "uta to chire zankyoo" };
        typeof(DesktopMusicCardWindow).GetField("_snapshot",flags)!.SetValue(card,MediaSnapshot.Disconnected with {
            Artwork = coverImage, IsConnected = true,
            Lyrics = new LyricsResult("fixture",new LyricDocument([before,line,next,new LyricLine(8,12,"\u30c0\u30fc\u30c0\u30e9 \u30c0\u30e9\u30c0\u30c0")],
                LyricsSyncType.LineSynced,"fixture"))
        });
        typeof(DesktopMusicCardWindow).GetMethod("SyncMultiStyleLyrics",flags)!.Invoke(card,[before,line,next,false,""]);
        typeof(DesktopMusicCardWindow).GetMethod("SyncDesktopMelody",flags)!.Invoke(card,null);
        typeof(DesktopMusicCardWindow).GetMethod("ApplyColorFieldAppearance",flags)!.Invoke(card,[false]);
        Assert.IsTrue((bool)typeof(DesktopMusicCardWindow).GetField("_appliedPortraitFlow",flags)!.GetValue(card)!);
        FrameworkElement Find(string n) => (FrameworkElement)card.FindName(n);
        var deck=Find("CardDeck"); var cover=Find("ArtworkStageHost"); var header=Find("TrackHeaderGrid");
        var lyrics=Find("LyricsStageHost"); var progress=Find("ProgressSection"); var translation=(TextBlock)Find("CurrentSubLyricText");
        var root=(FrameworkElement)card.Content;
        var geometry=DesktopCardLayoutPolicy.Resolve(DesktopCardStyle.PortraitVinyl,1.65,true);
        var size=new Size(geometry.WindowWidth,geometry.WindowHeight);
        root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
        double Y(FrameworkElement e) => e.TranslatePoint(new Point(),deck).Y;
        double X(FrameworkElement e) => e.TranslatePoint(new Point(),deck).X;
        Console.WriteLine($"cover {cover.ActualWidth} @ {X(cover)},{Y(cover)}; header {X(header)},{Y(header)}; lyrics height {lyrics.ActualHeight}; progress {Y(progress)}");
        Directory.CreateDirectory(dir!);
        var render=new RenderTargetBitmap((int)Math.Ceiling(size.Width*1.5),(int)Math.Ceiling(size.Height*1.5),144,144,PixelFormats.Pbgra32);
        render.Render(root);
        var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(render));
        using (var file=File.Create(Path.Combine(dir!,"Melos-Portrait-Rendered.png"))) encoder.Save(file);
        Assert.AreEqual(56,cover.ActualWidth,0.5);
        Assert.AreEqual(26,Find("PortraitArtworkHoverDisc").Width,.25);
        Assert.AreEqual(32,Find("WideArtworkHoverDisc").Width,.25);
        Assert.AreEqual(cover.ActualWidth,Find("ArtworkPlaybackButton").ActualWidth,.5);
        Find("ArtworkHoverOverlay").Opacity = 1;
        RenderCase(root, size, dir!, "Melos-Compact-Cover-Hover");
        Find("ArtworkHoverOverlay").Opacity = 0;
        Assert.IsTrue(X(header)>X(cover)+cover.ActualWidth);
        Assert.IsTrue(lyrics.ActualHeight>=240);
        Assert.IsTrue(Y(header)+header.ActualHeight<Y(lyrics));
        Assert.IsTrue(Y(translation)+translation.ActualHeight<Y(progress));
        Assert.IsTrue(translation.Text.Contains('\n') && Find("PortraitFollowingLyricText").Visibility==Visibility.Visible);
        var nextInk = (TextBlock)Find("NextLyricText");
        var following = (TextBlock)Find("PortraitFollowingLyricText");
        Assert.AreEqual(nextInk.FontFamily.Source,following.FontFamily.Source);
        Assert.AreEqual(nextInk.FontWeight,following.FontWeight);
        Assert.AreEqual(nextInk.FontSize,following.FontSize);
        var sampleWords = new LyricLine(0, 20, "First second") { Words = [new(0, 10, "First"), new(10, 20, "second")], Translation = "第一　第二" };
        var wordDoc = new LyricDocument([sampleWords], LyricsSyncType.SyllableSynced, "fixture");
        var cardType = typeof(DesktopMusicCardWindow);
        cardType.GetField("_snapshot",flags)!.SetValue(card, MediaSnapshot.Disconnected with {
            Artwork = coverImage, IsConnected = true, CanSeek = true, Position = 8, Duration = 167,
            Lyrics = new LyricsResult("fixture", wordDoc)
        });
        cardType.GetMethod("UpdateTimingAndLyrics", flags)!.Invoke(card, [true]);
        var kinetic = (AFMediaBar.Components.KineticLyricPresenter)Find("PortraitKineticLyric");
        Assert.AreEqual(Visibility.Visible, kinetic.Visibility);
        Assert.AreEqual(Visibility.Collapsed, Find("CurrentLyricText").Visibility);
        var sampleTiming = LyricLanguagePresentationPolicy.ResolveLine(sampleWords,
            LyricLanguagePresentationPolicy.OutsideCapsule(SettingsManager.Current.LyricsLanguageMode), multiline: true).TimingLine!;
        Assert.IsTrue(kinetic.ResolveProgress(sampleTiming, 8) < kinetic.ResolveProgress(sampleTiming, 12));
        RenderCase(root, size, dir!, "Melos-Portrait-Word-Timing");
        var prelude = new LyricLine(6.97, 10, "Ooh, first line");
        var followingCue = new LyricLine(10, 14, "The next line wraps naturally here");
        cardType.GetField("_snapshot",flags)!.SetValue(card, MediaSnapshot.Disconnected with {
            Artwork = coverImage, IsConnected = true, CanSeek = true, Position = 6, Duration = 183,
            SourceId = "AppleInc.AppleMusicWin_nzyj5cx40ttqa!App", Lyrics = new("fixture",new([prelude,followingCue], LyricsSyncType.LineSynced, "fixture"))
        });
        cardType.GetMethod("UpdateTimingAndLyrics", flags)!.Invoke(card, [true]);
        Assert.AreEqual("•••", ((TextBlock)Find("CurrentLyricText")).Text);
        Assert.AreEqual(((TextBlock)Find("CurrentLyricText")).FontSize, ((TextBlock)Find("NextLyricText")).FontSize);
        Assert.AreEqual(FontWeights.Bold, ((TextBlock)Find("NextLyricText")).FontWeight);
        Assert.AreEqual(7d, (double)cardType.GetField("_nextLyricSeekSeconds",flags)!.GetValue(card)!, .001);
        Assert.AreSame(followingCue, ((Button)Find("PortraitFollowingLyricButton")).Tag);
        RenderCase(root, size, dir!, "Melos-Prelude-Lyric-Seek");
        var sabrinaKey = VerifiedAppleArtworkCache.Key("Sabrina Carpenter", "emails i can't send fwd:");
        var sabrinaPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AFMediaBar", "verified-apple-artwork", sabrinaKey + ".jpg");
        sabrinaPath = Environment.GetEnvironmentVariable("MELOS_PALETTE_REFERENCE") ?? sabrinaPath;
        if (File.Exists(sabrinaPath))
        {
            BitmapSource sabrina = new BitmapImage(new Uri(sabrinaPath, UriKind.Absolute));
            typeof(DesktopMusicCardWindow).GetField("_snapshot", flags)!.SetValue(card, MediaSnapshot.Disconnected with {
                IsConnected = true, Artwork = sabrina, Title = "Nonsense", Artist = "Sabrina Carpenter",
                Lyrics = new LyricsResult("palette-fixture", new([before, sampleWords, next], LyricsSyncType.LineSynced, "fixture"))
            });
            ((Image)Find("ArtworkImage")).Source = sabrina;
            SetText("TitleText", "Nonsense"); SetText("ArtistText", "Sabrina Carpenter");
            typeof(DesktopMusicCardWindow).GetMethod("ApplyColorFieldAppearance",flags)!.Invoke(card,[false]);
            var dye = (PanelColorFieldPolicy.ColorFieldPalette)typeof(DesktopMusicCardWindow).GetField("_activeColorField", flags)!.GetValue(card)!;
            Console.WriteLine($"Sabrina portrait: {dye.FieldStart} {dye.FieldMid} {dye.FieldEnd} / {dye.Orb1Core} {dye.Orb2Core} {dye.Orb3Core}");
            Assert.IsTrue(dye.FieldMid.R > dye.FieldMid.B + 24, "Warm album body must not become gray.");
            Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(Colors.White,dye.FieldMid) >= 5.6);
            RenderCase(root, size, dir!, "Melos-Portrait-Nonsense");
        }
        var styles = Enum.GetValues<DesktopCardStyle>();
        var reputationKey = VerifiedAppleArtworkCache.Key("Taylor Swift","reputation");
        var reputationPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AFMediaBar","verified-apple-artwork", reputationKey + ".jpg");
        BitmapSource album = File.Exists(reputationPath)
            ? new BitmapImage(new Uri(reputationPath,UriKind.Absolute)) : coverImage;
        foreach(var style in styles)
        foreach(bool reading in new[]{true,false})
        {
            typeof(DesktopMusicCardWindow).GetMethod("ApplyStyleAndScaleGeometry",flags)!.Invoke(card,[style,1.0,reading,false,false]);
            foreach(string artSlot in new[]{"WideArtworkImage","BarArtworkImage","SquareArtworkImage","ArtworkImage"})
            {
                var image=(Image)Find(artSlot); image.Source=style == DesktopCardStyle.FlagshipWidescreen ? album : coverImage; image.Opacity=1; image.Visibility=Visibility.Visible;
            }
            typeof(DesktopMusicCardWindow).GetMethod("SyncMultiStyleLyrics",flags)!.Invoke(card,[before,line,next,false,""]);
            typeof(DesktopMusicCardWindow).GetMethod("SyncDesktopMelody",flags)!.Invoke(card,null);
            var box=DesktopCardLayoutPolicy.Resolve(style,1,reading);
            RenderCase(root, new Size(box.WindowWidth,box.WindowHeight),dir!,$"Desktop-{style}-{reading}");
            if (style == DesktopCardStyle.PortraitVinyl && !reading)
            {
                var portrait = Find("PortraitVinylStage");
                double inset = cover.TranslatePoint(new Point(), portrait).X;
                double right = portrait.ActualWidth - inset - cover.ActualWidth;
                Assert.AreEqual(256, cover.ActualWidth, .5);
                Assert.AreEqual(cover.ActualWidth, cover.ActualHeight, .5);
                Assert.IsTrue(inset >= 20 && right >= 20);
                Assert.AreEqual(inset, right, 2);
                Assert.IsNull(((Image)Find("ArtworkImage")).OpacityMask);
                var refs = Environment.GetEnvironmentVariable("MELOS_SQUARE_REFERENCE");
                if (File.Exists(refs))
                {
                    BitmapSource reference = new BitmapImage(new Uri(refs!, UriKind.Absolute));
                    ((Image)Find("ArtworkImage")).Source = reference;
                    SetText("TitleText","Sugar Talking"); SetText("ArtistText","Sabrina Carpenter");
                    RenderCase(root, new Size(box.WindowWidth,box.WindowHeight),dir!,"Melos-Sugar-Talking-Inset-Cover");
                }
            }
        }

        using var audio = new AudioMonitorService();
        var display = new DisplayMonitorService();
        var prune = new MemoryPruneCoordinator(null!,catalog,null!,[]);
        var panel = new TaskbarFullPanelWindow(service,null!,appearance,display,favourite,audio,prune);
        var panelType=typeof(TaskbarFullPanelWindow);
        panelType.GetField("_snapshot",flags)!.SetValue(panel,MediaSnapshot.Disconnected with
        {
            IsConnected=true,Title="Don't Blame Me",Artist="Taylor Swift",Artwork=album,
            Lyrics=new LyricsResult("test",new LyricDocument([before,line,next],LyricsSyncType.LineSynced,"test"))
        });
        var panelImage=(Image)panel.FindName("ArtworkImage");
        panelImage.Source=album; panelImage.Opacity=1;
        ((TextBlock)panel.FindName("TitleText")).Text="Don't Blame Me";
        ((TextBlock)panel.FindName("ArtistText")).Text="Taylor Swift";
        var panelRoot=(FrameworkElement)panel.Content;
        var hero=(FrameworkElement)panel.FindName("HeroDeck");
        var shaft=(FrameworkElement)panel.FindName("JacketVisualLayer");
        var credits=(FrameworkElement)panel.FindName("MediaTextPanel");
        var continuation=(FrameworkElement)panel.FindName("ArtworkContinuityHost");
        panelType.GetMethod("ApplyPanelDensity",flags)!.Invoke(panel,null);
        panelType.GetMethod("UpdateLyrics",flags)!.Invoke(panel,null);
        RenderCase(panelRoot,new Size(panel.Width,hero.Height*1.8+90),dir!,"Taskbar-Expanded");
        var imageTop=shaft.TranslatePoint(new Point(),hero).Y;
        var imageBottom=shaft.TranslatePoint(new Point(0,shaft.ActualHeight),hero).Y;
        var mask=(LinearGradientBrush)shaft.OpacityMask;
        Console.WriteLine($"Expanded cover: y={imageTop} to {imageBottom}; card height={hero.Height}; side fade only={mask.StartPoint.Y==mask.EndPoint.Y}");
        Assert.AreEqual(0,imageTop,.5);
        Assert.AreEqual(hero.Height,imageBottom,.5);
        Assert.AreEqual(mask.StartPoint.Y,mask.EndPoint.Y);
        Assert.AreEqual((byte)0,mask.GradientStops[^1].Color.A);
        Assert.IsNull(((Border)panel.FindName("ArtworkImageClipHost")).OpacityMask);
        Assert.AreEqual(Visibility.Collapsed,continuation.Visibility);
    }

    private static void RenderCase(FrameworkElement root, Size size, string dir, string key)
    {
        root.Measure(size); root.Arrange(new Rect(size)); root.UpdateLayout();
        var image=new RenderTargetBitmap((int)Math.Ceiling(size.Width),(int)Math.Ceiling(size.Height),96,96,PixelFormats.Pbgra32);
        image.Render(root);
        var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
        using var output=File.Create(Path.Combine(dir,key+".png")); png.Save(output);
    }
}