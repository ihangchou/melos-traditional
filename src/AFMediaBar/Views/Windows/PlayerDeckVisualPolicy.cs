using System.Windows.Media;
using AFMediaBar.Classes.Services;

namespace AFMediaBar.Views.Windows;

/// <summary>Shared visual contract for the Apple Music favorite and the compact edge progress rail.</summary>
internal static class PlayerDeckVisualPolicy
{
    internal static Color FavoriteInk(PanelColorFieldPolicy.ColorFieldPalette field,bool appleMusic,bool liked) =>
        liked ? appleMusic ? field.DockInkStrong : field.HeartActive : field.DockInk;

    internal static (Color Primary,Color? Secondary,bool Chromatic) AlignAlbumProgress(
        PanelColorFieldPolicy.ColorFieldPalette field,Color primary,Color? secondary,bool chromatic,bool reconcile)
    {
        if (!reconcile)return (primary,secondary,chromatic);
        var rail=OklchColor.FromColor(primary);
        if (!field.IsLightSurface)
        {
            var surface=OklchColor.FromColor(field.FieldMid);
            if(surface.C>=.015 && (!chromatic || OklchColor.HueDistance(surface.H,rail.H)>42))
                return (field.LyricSung,chromatic ? primary : secondary,true);
        }
        else
        {
            var peak=OklchColor.FromColor(field.LyricPeak);
            if(peak.C>=.030 && (!chromatic || OklchColor.HueDistance(peak.H,rail.H)>48))
                return (field.LyricPeak,secondary,true);
        }
        return (primary,secondary,chromatic);
    }

    internal static void ApplyEdgeProgress(PanelColorFieldPolicy.ColorFieldPalette field,
        Color primary,Color? secondary,bool chromatic,bool focus,bool solid,
        Action<string,Color> setSolid,Action<string,Color[]> setGradient)
    {
        var rail=CapsuleGlowPolicy.ResolveProgressRailPalette(primary,secondary,
            isDarkTheme:!field.IsLightSurface,isChromatic:chromatic,useFocusPalette:focus);
        Color glow=solid?field.ProgressGlow:focus?rail.GlowEnd:rail.Tip;
        byte glowAlpha=solid?glow.A:focus?rail.GlowEnd.A:field.IsLightSurface?(byte)0x38:(byte)0x84;
        Color preview=solid?(field.IsLightSurface?Alpha(field.DockInkStrong,0x18):Alpha(Colors.White,0x22))
            :field.IsLightSurface?Color.FromArgb(0x18,0x16,0x14,0x13):Alpha(Colors.White,0x24);
        Color previewTip=solid?(field.IsLightSurface?Alpha(field.DockInkStrong,0x3c):Alpha(Colors.White,0x46))
            :field.IsLightSurface?Color.FromArgb(0x3c,0x16,0x14,0x13):Alpha(Colors.White,0x4c);
        Color[] sheen=solid
            ? [Alpha(Colors.White,0),field.IsLightSurface?Alpha(field.DockInkStrong,0x1e):Alpha(Colors.White,0x36)]
            : focus ? [Alpha(rail.Tip,0),rail.TipSheen]
            : [Alpha(Colors.White,0),Alpha(Colors.White,field.IsLightSurface?(byte)0x28:(byte)0x4c)];

        setSolid("HiFiEdgeTrackBrush",solid?field.ProgressTrack:rail.TrackStart);
        setGradient("HiFiEdgeProgressFill",solid
            ? [field.ProgressTail,field.ProgressTip,field.ProgressTip] : [rail.Tail,rail.Body,rail.Tip]);
        setGradient("HiFiEdgeProgressTipSheen",sheen);
        setSolid("HiFiEdgeProgressGlow",Alpha(glow,glowAlpha));
        setGradient("HiFiEdgeProgressGlowBrush",[Alpha(glow,0),Alpha(glow,(byte)(glowAlpha*.42)),Alpha(glow,glowAlpha),Alpha(glow,(byte)(glowAlpha*.62))]);
        setGradient("HiFiEdgeThumbHaloBrush",[Alpha(glow,glowAlpha),Alpha(glow,(byte)(glowAlpha*.4)),Alpha(glow,0)]);
        setSolid("HiFiEdgeHoverPreviewBrush",preview);
        setSolid("HiFiEdgeHoverTipBrush",previewTip);
        setSolid("HiFiEdgeThumbBrush",solid||field.IsLightSurface?field.DockInkStrong:TowardWhite(rail.Tip,focus ? .45 : .72));
    }

    private static Color Alpha(Color color,byte alpha) => Color.FromArgb(alpha,color.R,color.G,color.B);
    private static Color TowardWhite(Color color,double t)
    {
        byte Channel(byte x) => (byte)Math.Round(x+(255-x)*t);
        return Color.FromRgb(Channel(color.R),Channel(color.G),Channel(color.B));
    }
}