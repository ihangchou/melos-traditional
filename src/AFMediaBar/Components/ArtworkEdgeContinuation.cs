using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace AFMediaBar.Components;
internal static class ArtworkEdgeContinuation
{
    internal const double Start=.64, End=1.09;
    // ReadingArea starts 24 DIP after the cover (224 DIP on the wide panel).
    // Finish the smooth artwork fade before the first glyph. A pale cover must
    // never bleed behind white lyrics on a dark album-derived colour field.
    internal static Brush MakeMask()
    {
        var brush=new LinearGradientBrush { StartPoint=new(0,.5), EndPoint=new(1,.5) };
        foreach(var (o,a) in new (double,byte)[]{(0,255),(.72,255),(.78,235),(.84,170),(.90,82),(.96,9),(1,0)})
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(a,255,255,255),o));
        brush.Freeze(); return brush;
    }
    internal static double FullBleedWidth(double cardWidth, double cardHeight) =>
        Math.Round(Math.Min(cardHeight * .88, cardWidth * .38));

    // One continuous, full-height image. The only transparent edge is the
    // handoff towards the lyrics; no second crop or top/bottom fade.
    internal static Brush MakeFullBleedMask()
    {
        var brush = new LinearGradientBrush { StartPoint = new(0,.5), EndPoint = new(1,.5) };
        brush.GradientStops.Add(new GradientStop(Colors.White,0));
        for (int i=0;i<=24;i++)
        {
            var t=i/24d;
            brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(255*(1-Smooth(t))),255,255,255),.61+.36*t));
        }
        // Leave a fully transparent guard band ahead of the lyric field.
        brush.GradientStops.Add(new GradientStop(Colors.Transparent,1));
        brush.Freeze();
        return brush;
    }

    internal static double Smooth(double x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
    internal static double AlphaAt(double u)=>1-Smooth((u-.78)/(End-.78));
    internal static Brush MakeContinuationMask()
    {
        var brush=new LinearGradientBrush {StartPoint=new(0,.5),EndPoint=new(1,.5)};
        for(int i=0;i<=64;i++)
        {
            double o=i/64d;
            byte a=(byte)Math.Round(255*AlphaAt(Start+(End-Start)*o));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(a,255,255,255),o));
        }
        brush.Freeze();return brush;
    }
    // The visual host applies the single fade to both the sampled cover and its
    // theme-aware caption shade. Never bake a black scrim into the image pixels.
    internal static BitmapSource Create(BitmapSource original, bool includeMask=true)
    {
        int side=Math.Min(original.PixelWidth,original.PixelHeight);
        var crop=new CroppedBitmap(original,new Int32Rect((original.PixelWidth-side)/2,(original.PixelHeight-side)/2,side,side));
        const int n=72,w=112,h=72;
        var small=new TransformedBitmap(crop,new ScaleTransform((double)n/side,(double)n/side));
        var rgba=new FormatConvertedBitmap(small,PixelFormats.Bgra32,null,0);
        int sw=rgba.PixelWidth,sh=rgba.PixelHeight,stride=sw*4;
        var src=new byte[stride*sh];rgba.CopyPixels(src,stride,0);var dst=new byte[w*h*4];

        for(int x=0;x<w;x++)
        {
            double u=Start+(End-Start)*x/(w-1), q=Smooth((u-.87)/(End-.87));
            double alpha=includeMask?AlphaAt(u):1;
            double sigma=2.5+q*12,centre=(sw-1)*Math.Min(.98,u);int rad=(int)Math.Ceiling(sigma*2.4);
            // Gaussian is separable. Compute the column's kernel once, then the horizontal
            // row averages and vertical averages, avoiding millions of repeated Exp calls.
            int count=rad+1;var offsets=new int[count];var kernel=new double[count];double sum=0;
            for(int k=0;k<count;k++){int d=-rad+k*2;offsets[k]=d;kernel[k]=Math.Exp(-d*d/(2*sigma*sigma));sum+=kernel[k];}
            var hb=new double[sh];var hg=new double[sh];var hr=new double[sh];
            for(int row=0;row<sh;row++)
            for(int k=0;k<count;k++)
            {
                int ix=Math.Clamp((int)Math.Round(centre+offsets[k]),0,sw-1);
                int i=row*stride+ix*4;double weight=kernel[k]/sum;
                hb[row]+=weight*src[i];hg[row]+=weight*src[i+1];hr[row]+=weight*src[i+2];
            }
            for(int y=0;y<h;y++)
            {
                double sy=(sh-1)*y/(double)(h-1),weight=1,b=0,g=0,r=0;
                for(int k=0;k<count;k++)
                {
                    int iy=Math.Clamp((int)Math.Round(sy+offsets[k]),0,sh-1);double factor=kernel[k]/sum;
                    b+=factor*hb[iy];g+=factor*hg[iy];r+=factor*hr[iy];
                }
                int p=(y*w+x)*4;
                dst[p]=(byte)Math.Clamp(Math.Round(b/weight*alpha),0,255);
                dst[p+1]=(byte)Math.Clamp(Math.Round(g/weight*alpha),0,255);
                dst[p+2]=(byte)Math.Clamp(Math.Round(r/weight*alpha),0,255);
                dst[p+3]=(byte)Math.Round(alpha*255);
            }
        }
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,dst,w*4);result.Freeze();return result;
    }
}