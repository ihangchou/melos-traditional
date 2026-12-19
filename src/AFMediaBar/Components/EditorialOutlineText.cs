using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace AFMediaBar.Components;

// TextBlock.OnRender is sealed. Keep its exact measurement and accessible text,
// while drawing its shaped vector glyphs in a lightweight, non-hit-testable overlay.
internal sealed class EditorialOutlineText : FrameworkElement
{
    private readonly Geometry _outline;
    private readonly Brush _ink;
    private EditorialOutlineText(Geometry outline,Brush ink)
    {
        _outline=outline;_ink=ink;
        IsHitTestVisible=false;
        RenderOptions.SetEdgeMode(this,EdgeMode.Unspecified);
    }
    internal static FrameworkElement Wrap(TextBlock text,double dpi)
    {
        if(string.IsNullOrWhiteSpace(text.Text))return text;
        var formatted=new FormattedText(text.Text,text.Language.GetSpecificCulture(),text.FlowDirection,
            new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),text.FontSize,Brushes.White,dpi);
        var geometry=formatted.BuildGeometry(new Point(0,0));
        if(geometry.IsEmpty())return text;
        if(geometry.CanFreeze)geometry.Freeze();
        var host=new Grid {VerticalAlignment=VerticalAlignment.Center,ClipToBounds=false,IsHitTestVisible=false,
            UseLayoutRounding=false,SnapsToDevicePixels=false};
        text.Opacity=0;
        host.Children.Add(text);
        host.Children.Add(new EditorialOutlineText(geometry,text.Foreground));
        return host;
    }
    protected override Size MeasureOverride(Size availableSize)=>new(0,0);
    protected override void OnRender(DrawingContext context)
    {
        // Grayscale coverage anti-aliasing on vector edges, not upscaled hinted glyph bitmaps.
        context.DrawGeometry(_ink,null,_outline);
    }
}