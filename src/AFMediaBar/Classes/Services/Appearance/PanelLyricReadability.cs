using System.Windows.Media;
namespace AFMediaBar.Classes.Services;

// Apple-like hierarchy: solid foreground on the sung line, readable upcoming words
// and a separate, legible translation, rather than stacking multiple dimming effects.
internal static class PanelLyricReadability
{
    internal readonly record struct Ink(Color Sung,Color Peak,Color Unsung,Color Context,Color Translation);
    internal static Color Blend(Color a,Color b,double t) => Color.FromRgb(
        (byte)Math.Round(a.R+(b.R-a.R)*t),(byte)Math.Round(a.G+(b.G-a.G)*t),(byte)Math.Round(a.B+(b.B-a.B)*t));
    internal static Color Composite(Color ink,Color surface,double opacity=1) =>
        Blend(surface,ink,ink.A/255d*opacity);
    internal static Ink Resolve(PanelColorFieldPolicy.ColorFieldPalette field)
    {
        var pole=field.IsLightSurface?Colors.Black:Colors.White;
        Color[] surfaces=[field.FieldStart,field.FieldMid,field.FieldEnd,field.Orb1Core,field.Orb2Core,field.Orb3Core];
        Color Fit(Color initial,byte alpha,double effectiveOpacity,double minimum)
        {
            for(int i=0;i<=20;i++)
            {
                var mixed=Blend(initial,pole,i/20d);
                var candidate=Color.FromArgb(alpha,mixed.R,mixed.G,mixed.B);
                if(surfaces.All(bg=>PanelArtworkPalettePolicy.ContrastRatio(Composite(candidate,bg,effectiveOpacity),bg)>=minimum))
                    return candidate;
            }
            return Color.FromArgb(alpha,pole.R,pole.G,pole.B);
        }
        var sung=Fit(Blend(field.LyricSung,pole,field.IsLightSurface?.42:.82),255,1,6.6);
        var peak=Fit(Blend(field.LyricPeak,sung,.82),255,1,6.6);
        var unsung=Fit(Blend(sung,field.LyricUnsung,.28),232,1,4.8);
        var context=Fit(Blend(field.LyricContext,sung,.48),255,.79,4.1);
        var translation=Fit(Blend(field.LyricContext,sung,.58),245,1,5.0);
        return new(sung,peak,unsung,context,translation);
    }
    // Contrast for the actual wide-card layer, after its one remaining opacity.
    // Shift ink rather than recolouring the user's album background.
    internal static (Color Context, Color Translation) ResolveWide(PanelColorFieldPolicy.ColorFieldPalette field)
    {
        var ink = Resolve(field);
        var pole = field.IsLightSurface ? Colors.Black : Colors.White;
        Color[] surfaces = [field.FieldStart,field.FieldMid,field.FieldEnd,field.Orb1Core,field.Orb2Core,field.Orb3Core];
        Color Fit(Color source, double opacity, double minimum)
        {
            for (int i=0; i<=20; i++)
            {
                var c = Blend(source,pole,i/20d);
                if (surfaces.All(bg => PanelArtworkPalettePolicy.ContrastRatio(Composite(c,bg,opacity),bg)>=minimum))
                    return c;
            }
            return pole;
        }
        return (Fit(Blend(ink.Sung,ink.Context,.68),.96,4.7), Fit(ink.Translation,1,5.1));
    }
        internal static PanelColorFieldPolicy.ColorFieldPalette CalmAlbumGround(PanelColorFieldPolicy.ColorFieldPalette field)
    {
        if(field.IsLightSurface) return field;
        var neutral=Color.FromRgb(18,18,21);
        Color Calm(Color c)=>Color.FromArgb(c.A,Blend(c,neutral,.16).R,Blend(c,neutral,.16).G,Blend(c,neutral,.16).B);
        return field with {FieldStart=Calm(field.FieldStart),FieldMid=Calm(field.FieldMid),FieldEnd=Calm(field.FieldEnd),
            SeamColor=Calm(field.SeamColor),Orb1Core=Calm(field.Orb1Core),Orb2Core=Calm(field.Orb2Core),Orb3Core=Calm(field.Orb3Core)};
    }
    internal static double ContextOpacity(double angle) => Math.Abs(angle)>=58 ? .64 : .85;
}