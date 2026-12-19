using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace AFMediaBar.Components;

// Preserves TextBlock layout, accessibility, localisation and animations. Only
// the visible ink is painted as an anti-aliased vector outline; multiline subtitles
// and the original context lyrics keep their full measured text and wrapping.
public sealed class EditorialTextOutlineOverlay : FrameworkElement
{
    public static readonly DependencyProperty SourceProperty=DependencyProperty.Register(nameof(Source),typeof(TextBlock),
        typeof(EditorialTextOutlineOverlay),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender,SourceChanged));
    public TextBlock? Source{get=>(TextBlock?)GetValue(SourceProperty);set=>SetValue(SourceProperty,value);}
    public static readonly DependencyProperty InkProperty=DependencyProperty.Register(nameof(Ink),typeof(Brush),
        typeof(EditorialTextOutlineOverlay),new FrameworkPropertyMetadata(Brushes.White,FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush Ink{get=>(Brush)GetValue(InkProperty);set=>SetValue(InkProperty,value);}
    private record struct ShapeKey(string Text,FontFamily Family,FontStyle Style,FontWeight Weight,FontStretch Stretch,
        double Size,double Width,double Height,double LineHeight,TextWrapping Wrapping,TextTrimming Trimming,
        TextAlignment Alignment,FlowDirection Flow,string Language,double Dpi,Vector SourceOffset);
    private ShapeKey? _key;
    private Geometry? _outline;
    private TextBlock? _observed;
    public EditorialTextOutlineOverlay()
    {
        IsHitTestVisible=false;Focusable=false;RenderOptions.SetEdgeMode(this,EdgeMode.Unspecified);
        Loaded+=(_,_)=>Attach(Source);
        Unloaded+=(_,_)=>Attach(null);
    }
    private static void SourceChanged(DependencyObject d,DependencyPropertyChangedEventArgs e)
    {
        var overlay=(EditorialTextOutlineOverlay)d;
        if(e.OldValue is TextBlock old)old.SetCurrentValue(OpacityMaskProperty,null);
        overlay._key=null;
        overlay.Attach((TextBlock?)e.NewValue);
    }
    private void Attach(TextBlock? text)
    {
        if(ReferenceEquals(_observed,text))return;
        if(_observed is not null){_observed.LayoutUpdated-=SourceLayoutUpdated;_observed.SetCurrentValue(OpacityMaskProperty,null);}
        _observed=text;_key=null;
        if(text is not null)
        {
            // Match FormattedText's natural widths so the measured source and vector
            // outlines agree under fractional desktop scaling.
            TextOptions.SetTextFormattingMode(text,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(text,TextRenderingMode.Grayscale);
            // Wrapped / explicit-newline rows are painted by TextBlock, not this outline.
            // Keep them hinted at the row's real pixel density rather than inheriting
            // the animated hinting configured on a translucent parent.
            TextOptions.SetTextHintingMode(text,TextHintingMode.Fixed);
            text.LayoutUpdated+=SourceLayoutUpdated;
            Refresh();
        }
    }
    private void SourceLayoutUpdated(object? sender,EventArgs e)=>Refresh();
    private void Refresh()
    {
        var text=Source;
        if(text is null||string.IsNullOrWhiteSpace(text.Text)||text.ActualWidth<=0||text.ActualHeight<=0)
        {
            if(_outline is not null){_outline=null;_key=null;InvalidateVisual();}
            if(text is not null)text.SetCurrentValue(OpacityMaskProperty,null);
            return;
        }
        double dpi=VisualTreeHelper.GetDpi(text).PixelsPerDip;
        var key=new ShapeKey(text.Text,text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch,text.FontSize,
            text.ActualWidth,text.ActualHeight,text.LineHeight,text.TextWrapping,text.TextTrimming,text.TextAlignment,text.FlowDirection,text.Language.IetfLanguageTag,dpi,SourceOffset(text));
        if(_key is { } old && old.Equals(key))return;
        _key=key;
        try
        {
            // Leave wrapped text to the same native layout that measured its row.
            // An independent vector formatter can wrap at different breaks or spill into its subtitle.
            _outline=NeedsNativeWrap(text,dpi)?null:BuildOutline(text,dpi);
            if(_outline?.IsEmpty()==true)_outline=null;
        }
        catch(ArgumentException){_outline=null;}
        text.SetCurrentValue(OpacityMaskProperty,_outline is not null?Brushes.Transparent:null);
        InvalidateVisual();
    }
    internal static bool NeedsNativeWrap(TextBlock source,double dpi)
    {
        if(source.TextWrapping==TextWrapping.NoWrap)return false;
        if(source.Text.IndexOfAny(['\r','\n'])>=0)return true;
        var measure=new FormattedText(source.Text,source.Language.GetSpecificCulture(),source.FlowDirection,
            new Typeface(source.FontFamily,source.FontStyle,source.FontWeight,source.FontStretch),source.FontSize,Brushes.White,dpi);
        return measure.WidthIncludingTrailingWhitespace>source.ActualWidth-1;
    }
    internal static Geometry BuildOutline(TextBlock source,double dpi)
    {
        var ft=new FormattedText(source.Text,source.Language.GetSpecificCulture(),source.FlowDirection,
            new Typeface(source.FontFamily,source.FontStyle,source.FontWeight,source.FontStretch),source.FontSize,Brushes.White,dpi);
        ft.TextAlignment=source.TextAlignment;
        if(double.IsFinite(source.LineHeight)&&source.LineHeight>0)ft.LineHeight=source.LineHeight;
        bool wraps = source.TextWrapping != TextWrapping.NoWrap;
        bool trims = source.TextTrimming != TextTrimming.None;
        // WPF can round a snug one-line TextBlock down fractionally. A second
        // formatter must not invent ellipses for otherwise fully visible words.
        bool needsTrim = trims && ft.WidthIncludingTrailingWhitespace > source.ActualWidth + 0.75;
        if (wraps || needsTrim || source.TextAlignment!=TextAlignment.Left)
        {
            ft.MaxTextWidth=Math.Max(1, needsTrim || wraps ? source.ActualWidth :
                Math.Max(source.ActualWidth, ft.WidthIncludingTrailingWhitespace + 0.75));
            if(needsTrim) { ft.MaxLineCount = wraps ? int.MaxValue : 1; ft.Trimming = source.TextTrimming; }
        }
        var geometry=ft.BuildGeometry(new Point(0,0));
        if(geometry.CanFreeze)geometry.Freeze();
        return geometry;
    }
    private Vector SourceOffset(TextBlock text) =>
        VisualTreeHelper.GetParent(text) is { } parent && ReferenceEquals(parent, VisualTreeHelper.GetParent(this))
            ? VisualTreeHelper.GetOffset(text) - VisualTreeHelper.GetOffset(this) : default;

    protected override Size MeasureOverride(Size availableSize)=>new(0,0);
    protected override void OnRender(DrawingContext dc)
    {
        // LayoutUpdated normally prepares geometry before render. Also support
        // detached test/control rendering without a connected Window.
        if(_outline is null&&Source is not null)Refresh();
        if(_outline is not null)
        {
            // The source can be vertically centred inside its cell while the overlay
            // stretches. Align the same shaped ink to the source's arranged origin.
            var origin = _key?.SourceOffset ?? default;
            if (origin.X != 0 || origin.Y != 0)
            {
                dc.PushTransform(new TranslateTransform(origin.X, origin.Y));
                dc.DrawGeometry(Ink,null,_outline);
                dc.Pop();
            }
            else dc.DrawGeometry(Ink,null,_outline);
        }
    }
}