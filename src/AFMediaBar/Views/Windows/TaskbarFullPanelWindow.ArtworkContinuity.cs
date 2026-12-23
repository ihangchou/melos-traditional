using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Components;
namespace AFMediaBar.Views.Windows;
public partial class TaskbarFullPanelWindow
{
    private ImageSource? _continuityArtwork;
    private bool _fullBleedReadingCover;
    private static readonly Brush ReadingCoverMask = ArtworkEdgeContinuation.MakeFullBleedMask();
    private static readonly Brush ContinuityMask=ArtworkEdgeContinuation.MakeMask();
    private static readonly Brush ContinuationFade=ArtworkEdgeContinuation.MakeContinuationMask();
    private void SyncArtworkContinuity()
    {
        if(ArtworkContinuityHost is null || ArtworkContinuity is null || MediaInfoSection is null || LyricTheaterRoot is null)return;
        double side=MediaInfoSection.Width;
        if (_fullBleedReadingCover)
        {
            ArtworkContinuityHost.Visibility=Visibility.Collapsed;
            JacketVisualLayer.OpacityMask = !SystemParameters.HighContrast && (ArtworkImage.Source is not null || _panelMotionReady) ? ReadingCoverMask : null;
            ArtworkImageClipHost.OpacityMask = null;
            SleeveContactShadow.Visibility=Visibility.Collapsed;
            return;
        }
        bool enabled=ArtworkImage.Source is BitmapSource && !_showSquareSleeve
            && PanoramicPortrait.Visibility!=Visibility.Visible && LyricTheaterRoot.Visibility==Visibility.Visible
            && MediaInfoSection.Visibility==Visibility.Visible && side>0 && HeroDeck.Width>side+80 && !SystemParameters.HighContrast;
        if(!enabled)
        {
            ArtworkContinuityHost.Visibility=Visibility.Collapsed;JacketVisualLayer.OpacityMask=null;
            ArtworkImageClipHost.OpacityMask=null;
            if(ArtworkImage.Source is null){ArtworkContinuity.Source=null;_continuityArtwork=null;}
            return;
        }
        if(!ReferenceEquals(_continuityArtwork,ArtworkImage.Source))
        {
            try{ArtworkContinuity.Source=ArtworkEdgeContinuation.Create((BitmapSource)ArtworkImage.Source,includeMask:false);_continuityArtwork=ArtworkImage.Source;}
            catch(Exception){ArtworkContinuityHost.Visibility=Visibility.Collapsed;JacketVisualLayer.OpacityMask=null;
            ArtworkImageClipHost.OpacityMask=null;return;}
        }
        ArtworkContinuityHost.Height=side;
        ArtworkContinuityHost.Width=side*(ArtworkEdgeContinuation.End-ArtworkEdgeContinuation.Start);
        ArtworkContinuityHost.Margin=new Thickness(side*ArtworkEdgeContinuation.Start,0,0,0);
        ArtworkImageClipHost.OpacityMask = null;
        ArtworkContinuity.OpacityMask = null;
        ArtworkContinuityHost.OpacityMask=ContinuationFade;
        ArtworkContinuityHost.Visibility=Visibility.Visible;JacketVisualLayer.OpacityMask=ContinuityMask;
        // The original physical-sleeve shadow creates a dark vertical seam exactly at the square boundary.
        SleeveContactShadow.Visibility=Visibility.Collapsed;
    }
}