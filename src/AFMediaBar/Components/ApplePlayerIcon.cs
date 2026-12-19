using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace AFMediaBar.Components;

/// <summary>An original rounded vector family for small player controls.</summary>
public sealed class ApplePlayerIcon : SymbolIcon
{
    private UIElement? _fallback;

    protected override UIElement InitializeChildren()
    {
        var fallback=base.InitializeChildren();
        _fallback=fallback;
        SyncFallback();
        return fallback;
    }

    private void SyncFallback()
    {
        if(_fallback is not null)
            _fallback.Visibility=OwnsSymbol(Symbol.ToString()) ? Visibility.Collapsed : Visibility.Visible;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if(e.Property==SymbolProperty || e.Property==FontSizeProperty)
        {
            SyncFallback();
            InvalidateMeasure();
        }
        if(e.Property==SymbolProperty || e.Property==FilledProperty ||
            e.Property==ForegroundProperty || e.Property==FontSizeProperty)InvalidateVisual();
    }

    protected override Size MeasureOverride(Size available)
    {
        var fallback=base.MeasureOverride(available);
        if(!OwnsSymbol(Symbol.ToString()))return fallback;
        double size=Math.Max(1,FontSize);
        return new Size(Math.Min(available.Width,size),Math.Min(available.Height,size));
    }

    internal static bool OwnsSymbol(string name) => GetKind(name)!=null;

    private static string? GetKind(string name)
    {
        foreach(var prefix in new[]{ "FullScreenMaximize","SpeakerMute","Speaker2","Speaker1","PinOff",
            "ChevronRight","ChevronDown","ArrowLeft","ArrowExit","ArrowSync","PlugConnected","DataBarVertical",
            "MoreHorizontal","MusicNote","Headphones","Checkmark","Settings","Dismiss","Sparkle","Grid",
            "Heart","Power","Info","Open","Pin"})
            if(name.StartsWith(prefix,StringComparison.Ordinal))return prefix;
        return null;
    }

    private static Geometry Path(string data)
    {
        var g=Geometry.Parse(data);
        g.Freeze();
        return g;
    }

    private static readonly Geometry Close=Path("M5.9,5.9 L18.1,18.1 M18.1,5.9 L5.9,18.1");
    private static readonly Geometry Expand=Path("M3.7,9.2 V5.7 Q3.7,3.7 5.7,3.7 H9.1 M14.9,3.7 H18.3 Q20.3,3.7 20.3,5.7 V9.2 M20.3,14.8 V18.3 Q20.3,20.3 18.3,20.3 H14.9 M9.1,20.3 H5.7 Q3.7,20.3 3.7,18.3 V14.8");
    private static readonly Geometry PinShape=Path("M8.1,3.5 H15.9 Q16.7,3.5 16.7,4.25 L16.7,5.2 Q16.7,5.9 15.5,6.4 V11 L18.2,13.7 Q18.8,14.5 18,15 H6 Q5.2,14.5 5.8,13.7 L8.5,11 V6.4 Q7.3,5.9 7.3,5.2 V4.25 Q7.3,3.5 8.1,3.5 Z");
    private static readonly Geometry PinStem=Path("M12,15.1 V20.8");
    private static readonly Geometry Slash=Path("M4.3,3.7 L20.2,20.6");
    private static readonly Geometry Speaker=Path("M4.1,9.15 H7.2 L11.45,5.65 Q12.2,5.05 12.45,6.05 V17.9 Q12.2,18.95 11.45,18.35 L7.2,14.8 H4.1 Q3.3,14.8 3.3,14 V9.95 Q3.3,9.15 4.1,9.15 Z");
    private static readonly Geometry SoundNear=Path("M15.9,9.1 Q18.7,12 15.9,14.9");
    private static readonly Geometry SoundFar=Path("M18.35,6.6 Q23,12 18.35,17.4");
    private static readonly Geometry Muted=Path("M16.3,10 L20.2,14 M20.2,10 L16.3,14");
    private static readonly Geometry Headphones=Path("M4.2,13.6 V11.8 A7.8,7.8 0 0 1 19.8,11.8 V13.6");
    private static readonly Geometry Chevron=Path("M9.2,5.7 L15.5,12 9.2,18.3");
    private static readonly Geometry Check=Path("M4.7,12.2 L9.6,17.1 19.4,7.3");
    private static readonly Geometry Arrow=Path("M19.8,12 H4.4 M10.6,5.9 L4.4,12 10.6,18.1");
    private static readonly Geometry Exit=Path("M11,4.2 H6.1 Q4,4.2 4,6.3 V17.7 Q4,19.8 6.1,19.8 H11 M9.5,12 H20 M15.9,7.8 L20,12 15.9,16.2");
    private static readonly Geometry Sync=Path("M20.25,10 A8.35,8.35 0 0 0 5.8,6.3 L3.7,8.6 M3.7,4.8 V8.6 H7.65 M3.75,14 A8.35,8.35 0 0 0 18.2,17.7 L20.3,15.4 M20.3,19.2 V15.4 H16.35");
    private static readonly Geometry Plug=Path("M9,3.8 V8.4 M15,3.8 V8.4 M7,8.5 H17 V11.15 A5,5 0 0 1 7,11.15 Z M12,16.2 V20.2");
    private static readonly Geometry Music=Path("M10,17.2 V6.9 Q10,6 11,5.8 L19.6,3.7 V15.2 M10,9 L19.6,6.7");
    private static readonly Geometry Heart=Path("M12,19.1 C11,18.6 4.05,14 4.05,9.75 C4.05,5.07 9.32,4.2 12,8 C14.68,4.2 19.95,5.07 19.95,9.75 C19.95,14 13,18.6 12,19.1 Z");
    private static readonly Geometry Sparkle=Path("M10.15,3.2 Q10.95,8.2 16.1,9.05 Q10.95,9.9 10.15,14.9 Q9.35,9.9 4.2,9.05 Q9.35,8.2 10.15,3.2 Z M17.7,12.6 Q18.25,15.25 21,15.8 Q18.25,16.35 17.7,19 Q17.15,16.35 14.4,15.8 Q17.15,15.25 17.7,12.6 Z");
    private static readonly Geometry PowerArc=Path("M7.08,5.7 A8,8 0 1 0 16.92,5.7 M12,3.35 V11.3");
    private static readonly Geometry Open=Path("M20,12.8 V18.0 Q20,20 18,20 H6 Q4,20 4,18 V6 Q4,4 6,4 H11.2 M13.25,4 H20 V10.75 M20,4 L10.7,13.3");

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        string? kind=GetKind(Symbol.ToString());
        if(kind is null || Foreground is not { } ink)return;
        double size=Math.Min(FontSize,Math.Min(ActualWidth,ActualHeight));
        if(size<=0)return;
        double scale=size/24;
        dc.PushTransform(new MatrixTransform(scale,0,0,scale,(ActualWidth-size)/2,(ActualHeight-size)/2));
        var pen=new Pen(ink,Filled && kind=="Settings" ? 2.8 : 1.95) {
            StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round
        };
        void Line(Geometry geometry) => dc.DrawGeometry(null,pen,geometry);
        void Dot(double x,double y,double r) => dc.DrawEllipse(ink,null,new Point(x,y),r,r);
        void Rounded(double x,double y,double w,double h,double r,bool filled) =>
            dc.DrawRoundedRectangle(filled?ink:null,filled?null:pen,new Rect(x,y,w,h),r,r);
        switch(kind)
        {
            case "Dismiss":Line(Close);break;
            case "FullScreenMaximize":Line(Expand);break;
            case "Pin":
            case "PinOff":
                dc.PushTransform(new RotateTransform(29,12,12));
                dc.DrawGeometry(Filled && kind=="Pin"?ink:null,pen,PinShape);
                Line(PinStem);
                dc.Pop();
                if(kind=="PinOff")Line(Slash);
                break;
            case "SpeakerMute":
            case "Speaker1":
            case "Speaker2":
                dc.DrawGeometry(ink,null,Speaker);
                if(kind=="SpeakerMute")Line(Muted);
                else{Line(SoundNear);if(kind=="Speaker2")Line(SoundFar);}
                break;
            case "Headphones":
                Line(Headphones);
                Rounded(3.65,12.2,4.5,6.65,1.3,true);
                Rounded(15.85,12.2,4.5,6.65,1.3,true);
                break;
            case "ChevronRight":Line(Chevron);break;
            case "ChevronDown":dc.PushTransform(new RotateTransform(90,12,12));Line(Chevron);dc.Pop();break;
            case "Checkmark":Line(Check);break;
            case "ArrowLeft":Line(Arrow);break;
            case "ArrowExit":Line(Exit);break;
            case "ArrowSync":Line(Sync);break;
            case "PlugConnected":Line(Plug);break;
            case "MusicNote":
                Line(Music);
                dc.DrawEllipse(ink,null,new Point(7.4,17.25),3.1,2.35);
                dc.DrawEllipse(ink,null,new Point(17,15.2),3.1,2.35);
                break;
            case "DataBarVertical":
                Rounded(4.2,11.5,3.4,8.3,1.2,true);
                Rounded(10.3,4.1,3.4,15.7,1.2,true);
                Rounded(16.4,8.2,3.4,11.6,1.2,true);
                break;
            case "MoreHorizontal":Dot(5.5,12,1.45);Dot(12,12,1.45);Dot(18.5,12,1.45);break;
            case "Grid":
                foreach(double x in new[]{4d,13.3})foreach(double y in new[]{4d,13.3})
                    Rounded(x,y,6.7,6.7,1.55,Filled);
                break;
            case "Heart":dc.DrawGeometry(Filled?ink:null,pen,Heart);break;
            case "Sparkle":dc.DrawGeometry(ink,null,Sparkle);break;
            case "Power":Line(PowerArc);break;
            case "Open":Line(Open);break;
            case "Info":
                dc.DrawEllipse(null,pen,new Point(12,12),8.3,8.3);
                Dot(12,8.05,1.05);
                dc.DrawLine(pen,new Point(12,11.2),new Point(12,15.9));
                break;
            case "Settings":
                dc.DrawEllipse(null,pen,new Point(12,12),6.65,6.65);
                dc.DrawEllipse(null,pen,new Point(12,12),2.15,2.15);
                for(int i=0;i<8;i++)
                {
                    dc.PushTransform(new RotateTransform(i*45,12,12));
                    dc.DrawLine(pen,new Point(12,3.45),new Point(12,5.15));
                    dc.Pop();
                }
                break;
        }
        dc.Pop();
    }
}

/// <summary>Creates the same icon for WPF-UI menu icon properties.</summary>
[MarkupExtensionReturnType(typeof(ApplePlayerIcon))]
public sealed class ApplePlayerGlyphExtension : MarkupExtension
{
    public ApplePlayerGlyphExtension() { }
    public ApplePlayerGlyphExtension(SymbolRegular symbol) => Symbol=symbol;
    [ConstructorArgument("symbol")] public SymbolRegular Symbol { get; set; }
    public double FontSize { get; set; } = 14;
    public bool Filled { get; set; }
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new ApplePlayerIcon { Symbol=Symbol,FontSize=FontSize,Filled=Filled };
}