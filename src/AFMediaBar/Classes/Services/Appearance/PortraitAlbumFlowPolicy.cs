using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AFMediaBar.Classes.Services;

// Sample regions independently so a green cover does not collapse the full card to one green.
internal static class PortraitAlbumFlowPolicy
{
    private sealed record Samples(Color? Upper, Color? Left, Color? Right);
    private static readonly ConditionalWeakTable<BitmapSource, Samples> Cache = new();

    internal static PanelColorFieldPolicy.ColorFieldPalette Build(
        PanelColorFieldPolicy.ColorFieldPalette baseField, ImageSource source, Color primary, Color secondary)
    {
        var sampled = source is BitmapSource bitmap
            ? Cache.GetValue(bitmap, static image => Read(image)) : new Samples(null,null,null);
        var upper = sampled.Upper ?? primary;
        var left = sampled.Left ?? secondary;
        var right = sampled.Right ?? primary;

        // Reuse the large player's album dye as the body. An average of beige
        // paper, pale skin and white fabric is a highlight, not a background hue.
        // Regional swatches still control the moving lights, so unlike a flat
        // wash a genuinely multicolour cover keeps its distinct lights.
        var top = Surface(baseField.FieldStart, upper, .51, .25);
        var middle = Surface(baseField.FieldMid, left, .42, .22);
        var bottom = Surface(baseField.FieldEnd, right, .28, .15);
        var rim = Surface(baseField.Orb1Core, upper, .58, .33);
        Color Region(Color album, Color local, double level)
        {
            var a = OklchColor.FromColor(album);
            var b = OklchColor.FromColor(local);
            double distance = Math.Abs(a.H - b.H);
            bool distinct = b.C > .075 && (a.C < .035 || Math.Min(distance, 360 - distance) > 42);
            return Surface(album, local, level, distinct ? .84 : .31);
        }
        return baseField with
        {
            IsLightSurface=false, FieldStart=top, FieldMid=middle, FieldEnd=bottom, SeamColor=middle,
            Orb1Core=Region(baseField.Orb1Core, upper, .60), Orb2Core=Region(baseField.Orb2Core, left, .50), Orb3Core=Region(baseField.Orb3Core, right, .46),
            AccentHighlight=null, ShadowUndertone=null,
            DockInk=Color.FromRgb(230,232,236), DockInkStrong=Colors.White,
            DockHover=Color.FromArgb(33,255,255,255), DockBorder=Color.FromArgb(47,255,255,255),
            LyricSung=Colors.White, LyricPeak=Colors.White, LyricUnsung=Color.FromRgb(188,194,205),
            LyricContext=Color.FromRgb(219,223,231), CardTopSheen=rim
        };
    }

    private static Color Surface(Color inherited, Color regional, double level, double ambient)
    {
        // Toning by scaling RGB retains the source hue/chroma instead of adding
        // a blue-grey veil. Lift the shared body only slightly for dark covers.
        Color Scale(Color color, double intensity)
        {
            double max = Math.Max(color.R, Math.Max(color.G, color.B));
            if (max <= 0) return color;
            double multiplier = Math.Min(1.17, 255 * intensity / max);
            return Color.FromRgb((byte)Math.Round(color.R * multiplier),
                (byte)Math.Round(color.G * multiplier), (byte)Math.Round(color.B * multiplier));
        }
        var dye = Scale(inherited, level);
        var local = Scale(regional, level);
        var candidate = PanelLyricReadability.Blend(dye, local, ambient);
        while (PanelArtworkPalettePolicy.ContrastRatio(Colors.White, candidate) < 5.6)
            candidate = PanelLyricReadability.Blend(candidate, Colors.Black, .10);
        return candidate;
    }

    internal static Vector Offset(int index, double seconds) => index switch
    {
        0 => new(Math.Sin(seconds*.24)*33, Math.Cos(seconds*.18)*26),
        1 => new(Math.Cos(seconds*.19+1.1)*38, Math.Sin(seconds*.22+.6)*31),
        _ => new(Math.Sin(seconds*.21+2.3)*30, Math.Cos(seconds*.16+1.7)*34)
    };

    private static Samples Read(BitmapSource source)
    {
        const int size=24;
        try
        {
            var bitmap=new TransformedBitmap(source, new ScaleTransform(
                size/(double)Math.Max(1,source.PixelWidth),size/(double)Math.Max(1,source.PixelHeight)));
            var rgba=new FormatConvertedBitmap(bitmap,PixelFormats.Bgra32,null,0);
            var w=rgba.PixelWidth; var h=rgba.PixelHeight;
            var bytes=new byte[w*h*4];
            rgba.CopyPixels(bytes,w*4,0);
            Color? Region(double xmin,double ymin,double xmax,double ymax)
            {
                double nr=0,ng=0,nb=0,total=0;
                for(int y=(int)(ymin*h);y<(int)(ymax*h);y++)
                for(int x=(int)(xmin*w);x<(int)(xmax*w);x++)
                {
                    int i=(y*w+x)*4;
                    if(bytes[i+3]<110)continue;
                    byte b=bytes[i],g=bytes[i+1],r=bytes[i+2];
                    double saturation=(Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b)))/255d;
                    double weight=(.42+1.8*saturation)*bytes[i+3]/255d;
                    nr+=weight*r;ng+=weight*g;nb+=weight*b;total+=weight;
                }
                return total>.01? Color.FromRgb((byte)(nr/total),(byte)(ng/total),(byte)(nb/total)):null;
            }
            return new(Region(0,0,1,.43),Region(0,.46,.48,1),Region(.52,.46,1,1));
        }
        catch(ArgumentException) { return new(null,null,null); }
        catch(InvalidOperationException) { return new(null,null,null); }
        catch(NotSupportedException) { return new(null,null,null); }
    }
}