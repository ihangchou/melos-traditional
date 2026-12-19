using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;

namespace AFMediaBar.Components;

// Movement comes only from the media clock. No independent looping animation.
internal static class StripeLyricFollow
{
    private static readonly ConditionalWeakTable<TextBlock, RowState> Rows = new();
    private sealed class RowState
    {
        public LyricLine? Line;
        public string? Text;
        public Typeface? Typeface;
        public double FontSize;
        public double Dpi;
        public double NaturalWidth;
        public double Offset;
        public TranslateTransform Transform = new();
    }

    internal static double ResolveOffset(double naturalWidth, double viewportWidth, double progress, double previous)
    {
        if (!double.IsFinite(naturalWidth) || !double.IsFinite(viewportWidth) || viewportWidth <= 0) return 0;
        double overflow = Math.Max(0, naturalWidth - viewportWidth);
        if (overflow < 2) return 0;
        double cursor = Math.Clamp(double.IsFinite(progress) ? progress : 0, 0, 1) * naturalWidth;
        return Math.Clamp(Math.Max(previous, cursor - viewportWidth * .63), 0, overflow);
    }

    internal static double? Progress(LyricLine? line, double position, bool timed, bool browsing) =>
        line is not null && timed && !browsing ? LyricHighlightPolicy.ResolveProgress(line, position) : null;

    internal static void Apply(TextBlock label, FrameworkElement viewport, LyricLine? line, double? progress)
    {
        var row = Rows.GetOrCreateValue(label);
        string text = label.Text ?? "";
        var face = new Typeface(label.FontFamily, label.FontStyle, label.FontWeight, label.FontStretch);
        double dpi = VisualTreeHelper.GetDpi(label).PixelsPerDip;
        bool newText = row.Text != text || !Equals(row.Typeface, face) || row.FontSize != label.FontSize || row.Dpi != dpi;
        if (newText)
        {
            var measure = new FormattedText(text, label.Language.GetSpecificCulture(), label.FlowDirection,
                face, label.FontSize, Brushes.White, dpi);
            row.NaturalWidth = Math.Ceiling(measure.WidthIncludingTrailingWhitespace + Math.Max(0, measure.OverhangTrailing) + 2);
            (row.Text, row.Typeface, row.FontSize, row.Dpi) = (text, face, label.FontSize, dpi);
        }
        if (!ReferenceEquals(row.Line, line) || newText || progress is null) row.Offset = 0;
        row.Line = line;
        double available = viewport.ActualWidth;
        if (available <= 0) return;
        bool moving = progress.HasValue && row.NaturalWidth > available + 2;
        label.SetCurrentValue(TextBlock.TextTrimmingProperty, moving ? TextTrimming.None : TextTrimming.CharacterEllipsis);
        double width = moving ? row.NaturalWidth : available;
        if (!label.Width.Equals(width)) label.SetCurrentValue(FrameworkElement.WidthProperty, width);
        if (!ReferenceEquals(label.RenderTransform, row.Transform)) label.SetCurrentValue(UIElement.RenderTransformProperty, row.Transform);
        row.Offset = moving ? ResolveOffset(row.NaturalWidth, available, progress!.Value, row.Offset) : 0;
        row.Transform.X = -row.Offset;
    }
}