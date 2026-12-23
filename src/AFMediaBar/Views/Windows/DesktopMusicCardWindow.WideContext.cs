using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AFMediaBar.Classes.Utils;
using System.Windows.Markup;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Appearance;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Classes.Settings;

namespace AFMediaBar.Views.Windows;

public partial class DesktopMusicCardWindow
{
    private LyricLine? _wideExtraPrevious, _wideExtraNext;

    private bool _wideFocusPreview, _wideHanReading;

    internal static double WideContextInk(int distance,bool upcoming,bool browsing,bool preview,bool accessible)
    {
        if (preview || browsing || accessible || distance<=0) return 1;
        // Match the taskbar's legible glyphs; lightness, not a time-varying
        // texture filter, gives the surrounding words their depth.
        return (Math.Clamp(distance,1,4),upcoming) switch
        {
            (1,false) => .78, (1,true) => .65,
            (2,false) => .42, (2,true) => .48,
            (3,_) => .30, _ => .22
        };
    }

    private void ApplyWideCueFocus(Button row,int distance,bool upcoming,bool preview)
    {
        if(row.Content is not FrameworkElement textSurface)return;
        double opacity=WideContextInk(distance,upcoming,_desktopWasBrowsing,preview,
            SystemParameters.HighContrast || _activeStyle!=DesktopCardStyle.FlagshipWidescreen);
        if(Math.Abs(textSurface.Opacity-opacity)>.001)textSurface.Opacity=opacity;
    }

    private void RefreshWideLyricFocus()
    {
        if(WidePrevLyricButton is null || WideNextLyricButton is null)return;
        ApplyWideCueFocus(WidePrevLyricButton,1,false,false);
        ApplyWideCueFocus(WideNextLyricButton,1,true,_wideFocusPreview);
        for(int i=0;i<WideEarlierContext.Children.Count;i++)
            ApplyWideCueFocus((Button)WideEarlierContext.Children[i],WideEarlierContext.Children.Count+1-i,false,false);
        for(int i=0;i<WideLaterContext.Children.Count;i++)
            ApplyWideCueFocus((Button)WideLaterContext.Children[i],i+2,true,false);
    }

    internal static double WideRestAnchor(double viewport,double stack,double above,double topMargin)
    {
        if(!double.IsFinite(viewport)||!double.IsFinite(stack)||!double.IsFinite(above)||
            !double.IsFinite(topMargin)||viewport<=0||stack<=0||above<0||above>stack)
            return double.NaN;
        return (viewport-stack)/2+above+topMargin;
    }

    private double MeasureWideRestAnchor()
    {
        double width=WideLyricViewport.ActualWidth,height=WideLyricViewport.ActualHeight;
        if(width<1 || height<1)return double.NaN;
        // Measure only the small lyric stack. Avoid a synchronous whole-card arrange
        // between updating the text and setting the transform for the next frame.
        WideLyricRowsStack.Measure(new Size(width,double.PositiveInfinity));
        double top=0;
        foreach(FrameworkElement child in WideLyricRowsStack.Children)
        {
            if(child==WideActiveLyricHost)
                return WideRestAnchor(height,WideLyricRowsStack.DesiredSize.Height,top,child.Margin.Top);
            if(child.Visibility!=Visibility.Collapsed)top+=child.DesiredSize.Height;
        }
        return double.NaN;
    }

    internal static double ResolveWideAutoGlide(double oldIncomingY,double newActiveY,double currentOffset)
    {
        double start=currentOffset+oldIncomingY-newActiveY;
        return double.IsFinite(start) && start>.5 ? start : 0;
    }

    internal static TimeSpan WideAutoGlideDuration(double travel,double lineSeconds)
    {
        double duration=Math.Clamp(213+2.05*Math.Max(0,travel),230,332);
        if(double.IsFinite(lineSeconds) && lineSeconds>0)
            duration=Math.Min(duration,Math.Max(135,lineSeconds*650));
        return TimeSpan.FromMilliseconds(duration);
    }

    internal static (int Before,int After) FitWideContext(double height,double core,
        IReadOnlyList<double> before,IReadOnlyList<double> after)
    {
        if(!double.IsFinite(height)||!double.IsFinite(core)||height<=core)return (0,0);
        double remaining=height-core-12; // reserve headroom for lyric-roll animation
        int b=0,a=0;
        bool TryFit(IReadOnlyList<double> heights,ref int index)
        {
            if(index>=heights.Count || !double.IsFinite(heights[index]) ||
                heights[index]<=0 || heights[index]>remaining)return false;
            remaining-=heights[index++];
            return true;
        }

        // Preserve contiguous neighbouring lines, giving the first spare slot to the upcoming lyric.
        while(true)
        {
            bool hasAfter=TryFit(after,ref a);
            bool hasBefore=TryFit(before,ref b);
            if(!hasAfter&&!hasBefore)return (b,a);
        }
    }

    internal static bool UsesExtendedWideContext(double height, double scale) =>
        height >= 180 || (height >= 150 && scale >= 1.25);

    private void WideLyricViewport_SizeChanged(object sender,SizeChangedEventArgs e)
    {
        if(IsLoaded)UpdateWideContextRows();
    }

    private void UpdateWideContextRows()
    {
        if(WideEarlierContext is null || WideLaterContext is null || WideLyricViewport is null)return;
        WideEarlierContext.Children.Clear();
        WideLaterContext.Children.Clear();
        double width=WideLyricViewport.ActualWidth,height=WideLyricViewport.ActualHeight;
        if(_activeStyle!=DesktopCardStyle.FlagshipWidescreen || !_lyricsVisible || !_snapshot.IsConnected ||
            width<40 || height<105 || !UsesExtendedWideContext(height, _activeSpec.ScaleFactor) || _snapshot.Lyrics?.Document is not { Lines.Count: > 0 } doc)return;
        var language=LyricLanguagePresentationPolicy.OutsideCapsule(SettingsManager.Current.LyricsLanguageMode);
        var basis=TryFindResource("AppPlayerTextFontFamily") as FontFamily ?? SystemFonts.MessageFontFamily;
        var measure=new Size(width,double.PositiveInfinity);
        double core=0;
        foreach(var element in new FrameworkElement[]{WidePrevLyricButton,WideActiveLyricHost,WideNextLyricButton})
        {
            if(element.Visibility==Visibility.Collapsed)continue;
            element.Measure(measure);
            core+=element.DesiredSize.Height;
        }
        List<Button> Build(LyricLine? anchor,bool following)
        {
            var buttons=new List<Button>();
            int limit=_wideHanReading ? HanLyricReading.MaxExtraRowsPerSide(following ? _wideExtraPrevious is not null : _wideExtraNext is not null) : 3;
            double farHeight=_wideHanReading ? HanLyricReading.FarHeight : 18;
            for(int i=0;i<limit && anchor is not null;i++)
            {
                var step=ResolveNeighborLines(doc,anchor,anchor.Start);
                anchor=following ? step.Next : step.Prev;
                if(anchor is null)break;
                var lyric=LyricLanguagePresentationPolicy.ResolveLine(anchor,language,multiline:true);
                if(string.IsNullOrWhiteSpace(lyric.PrimaryText))break;
                var first=new TextBlock {
                    Text=lyric.PrimaryText,FontSize=_wideHanReading ? HanLyricReading.FarSize : 13.5,FontWeight=FontWeights.SemiBold,
                    TextWrapping=TextWrapping.Wrap,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
                    LineHeight=farHeight,MaxHeight=farHeight*2,TextTrimming=TextTrimming.CharacterEllipsis,Opacity=1
                };
                LocalizedLyricTypography.Apply(first,basis,LocalizedLyricTypography.ScriptFor(first.Text,doc));
                first.SetResourceReference(TextBlock.ForegroundProperty,"CardWideContextInk");
                var content=new StackPanel();
                content.Children.Add(first);
                if(!string.IsNullOrWhiteSpace(lyric.SecondaryText))
                {
                    var second=new TextBlock {
                        Text=lyric.SecondaryText,FontSize=11.5,FontWeight=FontWeights.Medium,
                        Language=XmlLanguage.GetLanguage("zh-TW"),Margin=new Thickness(0,2,0,0),
                        TextWrapping=TextWrapping.Wrap,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
                        LineHeight=16,MaxHeight=32,TextTrimming=TextTrimming.CharacterEllipsis,Opacity=1
                    };
                    second.SetResourceReference(TextBlock.ForegroundProperty,"CardWideContextInk");
                    content.Children.Add(second);
                }
                var button=new Button {
                    Content=content,Tag=anchor,ToolTip=lyric.PrimaryText,
                    Margin=following?new Thickness(0,7,0,0):new Thickness(0,0,0,7),
                    IsEnabled=_snapshot.CanSeek && doc.SyncType!=LyricsSyncType.Unsynced,
                    Style=TryFindResource("WideContextLyricButton") as Style
                };
                button.Click+=PortraitFollowingLyricButton_Click;
                button.Measure(measure);
                buttons.Add(button);
            }
            return buttons;
        }
        var before=Build(_wideExtraPrevious,false);
        var after=Build(_wideExtraNext,true);
        var fit=FitWideContext(height,core,before.Select(x=>x.DesiredSize.Height).ToArray(),
            after.Select(x=>x.DesiredSize.Height).ToArray());
        foreach(var row in before.Take(fit.Before).Reverse())WideEarlierContext.Children.Add(row);
        foreach(var row in after.Take(fit.After))WideLaterContext.Children.Add(row);
        RefreshWideLyricFocus();
    }
}