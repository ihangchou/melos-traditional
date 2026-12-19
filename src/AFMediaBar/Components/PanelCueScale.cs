using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AFMediaBar.Components;

/// <summary>卡片内音量刻度和定位游标，共用原有滑条命中区。 / Inline volume ticks and seek cursor over the native slider.</summary>
public sealed class PanelCueScale : Control
{
    /// <summary>归一化位置。 / Normalized position.</summary>
    public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
        nameof(Fraction), typeof(double), typeof(PanelCueScale),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>预览位置或音量百分比。 / Cue position or volume percentage.</summary>
    public double Fraction
    {
        get => (double)GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    /// <summary>音量用递增刻度。 / Use ascending ticks for volume.</summary>
    public bool IsVolume { get; init; }
    public static readonly DependencyProperty IsScrubbingProperty=DependencyProperty.Register(nameof(IsScrubbing),typeof(bool),typeof(PanelCueScale),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.AffectsRender));
    public bool IsScrubbing{get=>(bool)GetValue(IsScrubbingProperty);set=>SetValue(IsScrubbingProperty,value);}

    /// <inheritdoc/>
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 2 || h < 2 || !double.IsFinite(Fraction)) return;
        double progress = Math.Clamp(IsVolume ? Fraction / 100 : Fraction, 0, 1);
        if (IsVolume)
        {
            int count = Math.Clamp((int)(w / 3.2), 2, 48);
            int filled = (int)Math.Round(progress * count);
            for (int i = 0; i < count; i++)
            {
                if (i == filled) dc.PushOpacity(0.30);
                double t = (double)i / (count - 1);
                Tick(0.7 + (w - 1.4) * t, 1.25, 4 + t * 10);
            }
            if (filled < count) dc.Pop();
        }
        else
        {
            // Native-style preview thumb: a single round cue aligned to the target.
            // The slider continues to own the hover expansion, seeking and time preview.
            double radius = Math.Min(IsScrubbing?4.2:3.1,Math.Min(w,h)/2);
            double center = radius + (w - 2 * radius) * progress;
            dc.DrawEllipse(Foreground,null,new Point(center,h/2),radius,radius);
        }

        void Tick(double x, double width, double height) =>
            dc.DrawRoundedRectangle(Foreground, null, new Rect(x - width / 2, (h - height) / 2, width, height), width / 2, width / 2);
    }
}
