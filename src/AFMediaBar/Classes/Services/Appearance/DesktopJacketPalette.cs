using System.Windows.Media;

namespace AFMediaBar.Classes.Services;

// Use the same album field on the cover and the lyric pane. Only the narrow
// label areas are treated; transparent stops keep the jacket artwork intact.
internal static class DesktopJacketPalette
{
    internal readonly record struct Edge(Color Tint, Color Ink, byte Alpha);
    internal readonly record struct Edges(Edge Header, Edge Caption);

    internal static Edges Resolve(PanelColorFieldPolicy.ColorFieldPalette field)
    {
        Edge Make(Color ground, Color preferred, bool caption)
        {
            var light = field.IsLightSurface;
            var neutral = light ? Colors.White : Color.FromRgb(17, 15, 21);
            var pole = light ? Colors.Black : Colors.White;
            var tint = PanelLyricReadability.Blend(ground, neutral, light ? (caption ? .55 : .64) : .37);
            byte alpha = caption ? (byte)230 : (byte)204;
            Color limitingCover = light ? Colors.Black : Colors.White;
            var worst = PanelLyricReadability.Composite(Color.FromArgb(alpha, tint.R, tint.G, tint.B), limitingCover);
            // The text has its own 0.88 opacity in the jacket. Check that actual
            // composite too, rather than contrast on the tint colour alone.
            for (int i=0; i<=20; i++)
            {
                var ink = PanelLyricReadability.Blend(preferred, pole, i/20d);
                var text = PanelLyricReadability.Composite(ink, worst, .88);
                if (PanelArtworkPalettePolicy.ContrastRatio(text, worst) >= 4.7)
                    return new(tint, ink, alpha);
            }
            return new(tint, pole, alpha);
        }
        return new(Make(field.FieldStart, field.DockInkStrong, false),
                   Make(field.FieldEnd, field.LyricSung, true));
    }
}