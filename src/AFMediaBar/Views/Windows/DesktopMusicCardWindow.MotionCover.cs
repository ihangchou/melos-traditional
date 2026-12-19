using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Utils;
using AFMediaBar.Classes.Settings;

namespace AFMediaBar.Views.Windows;

public partial class DesktopMusicCardWindow
{
    private string? _motionCoverKey, _motionCoverFailedKey;
    private CancellationTokenSource? _motionCoverLookup;
    private readonly Dictionary<string,DateTimeOffset> _motionLookupRetry = new();
    private MediaElement? _motionCurrent, _motionNext;
    private bool _motionOpened, _motionNextReady, _motionPrewarming, _motionPreparingSwap, _motionFading;
    private bool _motionDecoderOpened, _motionHoldingOutgoing, _motionPreparingFile;
    private Uri? _motionSource;
    private long _motionOpenedAt, _motionLastAdvanceAt, _motionHoldAt;
    private double _motionLastPosition;
    private int _motionVersion;
    private bool? _motionPlayingApplied;

    internal static bool ShouldWarmMotionLoop(double secondsLeft) =>
        double.IsFinite(secondsLeft) && secondsLeft<=.85 && secondsLeft>=0;

    internal static bool CanRevealMotionFrame(bool decoderOpened,double positionMilliseconds) =>
        decoderOpened && double.IsFinite(positionMilliseconds) && positionMilliseconds>=100;

    internal static bool MotionNeedsStaticFallback(double millisecondsSinceProgress,bool holding,bool isPlaying) =>
        isPlaying && double.IsFinite(millisecondsSinceProgress) &&
        millisecondsSinceProgress>=(holding ? 700 : 1050);

    private void StartMotionClock()
    {
        _motionLastPosition=-1;
        _motionLastAdvanceAt=Stopwatch.GetTimestamp();
    }

    private void FallBackToStaticArtwork(string reason)
    {
        if(_motionCoverKey is null)return;
        _motionCoverFailedKey=_motionCoverKey;
        AppLogService.Current?.Warn("Artwork",$"Using static cover because the motion decoder {reason}: {_motionCoverKey}");
        ResetMotionCover();
    }

    internal static bool ShouldHoldOutgoingFrame(double secondsLeft) =>
        double.IsFinite(secondsLeft) && secondsLeft>=0 && secondsLeft<=.36;

    internal static bool CanFetchMotionCover(bool playing,bool hasMedia,bool lookupPending,bool retryDue) =>
        playing && !hasMedia && !lookupPending && retryDue;

    internal static string? PickMotionCoverKey(bool available,bool isAppleMusic,string? artist,string? album) =>
        available && isAppleMusic ? AppleMotionCatalog.KeyFor(artist,album) : null;

    private void RefreshMotionArtworkPresentation()
    {
        if(WideMotionCoverLayers is not null)WideMotionCoverLayers.Tag=_motionOpened ? "ready" : null;
        if(WideArtworkPlaceholder is not null)
            WideArtworkPlaceholder.Visibility=IsLandscape || _snapshot.Artwork is not null
                ? Visibility.Collapsed : Visibility.Visible;
        SyncDesktopArtworkContinuity();
    }

    private void SyncMotionCover()
    {
        if(WideMotionCover is null || WideMotionCoverNext is null)return;
        var album = _snapshot.AppleAlbumTitle;
        var artist = _snapshot.AppleAlbumArtist ?? _snapshot.Artist;
        var desired=PickMotionCoverKey(
            !_isClosing && IsVisible && WindowState!=WindowState.Minimized &&
            _activeStyle==DesktopCardStyle.FlagshipWidescreen && _snapshot.IsConnected &&
            !_hideArtwork && !SystemParameters.HighContrast && DesktopMotion.UseDecorativeEffects,
            NativeMediaTransport.IsAppleMusic(_snapshot.SourceId),artist,album);
        if(!string.Equals(desired,_motionCoverKey,StringComparison.Ordinal))
        {
            ResetMotionCover();
            _motionCoverKey=desired;
            if(desired is not null && _motionCoverFailedKey!=desired &&
                AppleMotionCoverPilot.ResolveLocalFile(desired) is { } path)OpenMotionCover(desired,path);
        }
        if(desired is not null && _motionCoverFailedKey!=desired &&
            !string.IsNullOrWhiteSpace(album) && !string.IsNullOrWhiteSpace(artist) &&
            CanFetchMotionCover(_snapshot.IsPlaying,_motionCurrent is not null || _motionPreparingFile,_motionCoverLookup is not null,
                !_motionLookupRetry.TryGetValue(desired,out var retry) || retry<=DateTimeOffset.UtcNow))
        {
            if(_motionLookupRetry.Count>128)_motionLookupRetry.Clear();
            _motionLookupRetry[desired]=DateTimeOffset.UtcNow.AddMinutes(3);
            _motionCoverLookup=new CancellationTokenSource(TimeSpan.FromSeconds(42));
            _=LoadCatalogMotionCover(desired,artist,album,_snapshot.Title,_motionCoverLookup);
        }
        if(!_motionOpened || _motionCurrent is null || _motionPlayingApplied==_snapshot.IsPlaying)return;
        _motionPlayingApplied=_snapshot.IsPlaying;
        if(_snapshot.IsPlaying){StartMotionClock();if(_motionHoldingOutgoing)_motionHoldAt=Stopwatch.GetTimestamp();else _motionCurrent.Play();if(_motionPrewarming||_motionPreparingSwap)_motionNext?.Play();}
        else{_motionCurrent.Pause();_motionNext?.Pause();}
    }

    private async Task LoadCatalogMotionCover(string key,string artist,string album,string title,CancellationTokenSource lookup)
    {
        var token=lookup.Token;
        try
        {
            var path=await AppleMotionCatalog.FindAndCacheAsync(key,artist,album,title,token);
            if(!token.IsCancellationRequested&&!_isClosing&&_motionCoverKey==key&&path is not null)OpenMotionCover(key,path);
        }
        finally
        {
            if(ReferenceEquals(_motionCoverLookup,lookup))
            {
                _motionCoverLookup=null;
                lookup.Dispose();
            }
        }
    }

    private async void OpenMotionCover(string key,string path)
    {
        if(_motionPreparingFile||_motionCurrent is not null)return;
        _motionPreparingFile=true;
        var generation=_motionVersion;
        var result=await AppleMotionTimeline.PrepareCacheAsync(path,AppleMotionCatalog.MaxCoverFileBytes);
        if(generation!=_motionVersion||_isClosing||_motionCoverKey!=key)return;
        _motionPreparingFile=false;
        if(!result.Ready)
        {
            FallBackToStaticArtwork("could not validate the cover timeline");
            return;
        }
        if(result.RemovedSeconds>0)
            AppLogService.Current?.Info("Artwork",$"Rebased Apple motion cover timeline by {result.RemovedSeconds:F3} seconds: {key}");
        AppLogService.Current?.Info("Artwork",$"Opening Apple motion cover on Widescreen: {key}");
        _motionCurrent=WideMotionCover;_motionNext=WideMotionCoverNext;
        Panel.SetZIndex(_motionCurrent,1);Panel.SetZIndex(_motionNext,0);
        _motionSource=new Uri(path,UriKind.Absolute);
        _motionOpenedAt=Stopwatch.GetTimestamp();
        StartMotionClock();
        _motionCurrent.Source=_motionNext.Source=_motionSource;
        _motionCurrent.Play();_motionNext.Play();
    }

    private void ResetMotionCover()
    {
        if(WideMotionCover is null||WideMotionCoverNext is null)return;
        bool hadMotion=_motionOpened;
        ++_motionVersion;
        _motionCoverLookup?.Cancel();_motionCoverLookup?.Dispose();_motionCoverLookup=null;
        _motionSource=null;
        _motionOpenedAt=_motionLastAdvanceAt=_motionHoldAt=0;
        _motionLastPosition=0;
        _motionDecoderOpened=_motionHoldingOutgoing=_motionPreparingFile=false;
        _motionOpened=_motionNextReady=_motionPrewarming=_motionPreparingSwap=_motionFading=false;
        _motionCurrent=_motionNext=null;
        _motionPlayingApplied=null;
        foreach(var player in new[]{WideMotionCover,WideMotionCoverNext})
        {
            player.BeginAnimation(OpacityProperty,null);
            player.Opacity=0;player.Close();player.Source=null;
        }
        if(hadMotion)RefreshMotionArtworkPresentation();
    }

    private void MotionCoverOpened(object sender,RoutedEventArgs e)
    {
        if(_isClosing||_motionCoverKey is null||sender is not MediaElement { HasVideo:true,Source:not null } player)return;
        if(player==_motionNext)
        {
            _motionNextReady=true;_motionPrewarming=true;return;
        }
        if(player==_motionCurrent)_motionDecoderOpened=true;
    }

    private void RevealFirstMotionFrame(MediaElement current)
    {
        _motionOpened=true;
        StartMotionClock();
        _motionPlayingApplied=_snapshot.IsPlaying;
        if(!_snapshot.IsPlaying)current.Pause();
        // The real static cover (or neutral sleeve) stays beneath the video.
        // MediaOpened is metadata only; never use it to expose the video surface.
        current.Opacity=1;
        current.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(160)));
        RefreshMotionArtworkPresentation();
        AppLogService.Current?.Info("Artwork",$"Opened Apple motion cover on Widescreen after first-frame progress: {_motionCoverKey} ({current.NaturalVideoWidth}x{current.NaturalVideoHeight}, playing={_snapshot.IsPlaying})");
    }

    private void TickMotionCover()
    {
        if(_motionCurrent is not { } current || _motionNext is not { } next)return;
        if(_motionPrewarming && CanRevealMotionFrame(_motionNextReady,next.Position.TotalMilliseconds))
        {
            _motionPrewarming=false;
            next.Pause();
        }
        if(!_motionOpened)
        {
            if(CanRevealMotionFrame(_motionDecoderOpened,current.Position.TotalMilliseconds))
                RevealFirstMotionFrame(current);
            else if(_motionOpenedAt!=0 && Stopwatch.GetElapsedTime(_motionOpenedAt).TotalSeconds>=3)
                FallBackToStaticArtwork("did not provide a first frame");
            return;
        }
        if(!_snapshot.IsPlaying || _motionFading)return;
        if(_motionHoldingOutgoing)
        {
            if(_motionHoldAt!=0 && MotionNeedsStaticFallback(Stopwatch.GetElapsedTime(_motionHoldAt).TotalMilliseconds,true,true))
            {
                FallBackToStaticArtwork("did not provide the next loop frame in time");
                return;
            }
        }
        else
        {
            double position=current.Position.TotalMilliseconds;
            if(position>_motionLastPosition+6)
            {
                _motionLastPosition=position;
                _motionLastAdvanceAt=Stopwatch.GetTimestamp();
            }
            else if(_motionLastAdvanceAt!=0 &&
                MotionNeedsStaticFallback(Stopwatch.GetElapsedTime(_motionLastAdvanceAt).TotalMilliseconds,false,true))
            {
                FallBackToStaticArtwork("stopped advancing");
                return;
            }
        }
        if(!current.NaturalDuration.HasTimeSpan)return;
        double secondsLeft=(current.NaturalDuration.TimeSpan-current.Position).TotalSeconds;
        if(_motionNextReady && !_motionPreparingSwap && (ShouldWarmMotionLoop(secondsLeft)||_motionHoldingOutgoing))
        {
            _motionPrewarming=false;
            _motionPreparingSwap=true;
            next.Play();
        }
        if(!_motionHoldingOutgoing && ShouldHoldOutgoingFrame(secondsLeft))
        {
            // Park on a valid frame before the codec reaches the end and clears its surface.
            current.Pause();
            _motionHoldingOutgoing=true;
            _motionHoldAt=Stopwatch.GetTimestamp();
        }
        if(_motionHoldingOutgoing && _motionPreparingSwap &&
            CanRevealMotionFrame(_motionNextReady,next.Position.TotalMilliseconds))
            SwapMotionCover(current,next);
    }

    private void SwapMotionCover(MediaElement old,MediaElement next)
    {
        if(_motionFading)return;
        _motionFading=true;_motionPreparingSwap=false;
        Panel.SetZIndex(next,1);Panel.SetZIndex(old,0);
        next.Opacity=1;
        var gen=_motionVersion;
        var dissolve=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(110));
        dissolve.Completed+=(_,_)=>{
            if(gen!=_motionVersion)return;
            next.BeginAnimation(OpacityProperty,null);
            old.BeginAnimation(OpacityProperty,null);
            old.Opacity=0;
            _motionCurrent=next;_motionNext=old;_motionFading=false;_motionHoldingOutgoing=false;
            _motionHoldAt=0;
            StartMotionClock();
            _motionNextReady=false;_motionPrewarming=false;
            old.Close();old.Source=null;
            // Reopen the spent decoder rather than seeking its exhausted
            // fragmented MP4 stream to zero and accepting a stale position.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(() =>
            {
                if(gen!=_motionVersion || _isClosing || _motionNext!=old || _motionSource is null)return;
                old.Source=_motionSource;
                old.Play();
            }));
            if(!_snapshot.IsPlaying)next.Pause();
            AppLogService.Current?.Info("Artwork",$"Apple motion cover loop handed off while outgoing frame was held: {_motionCoverKey}");
        };
        next.BeginAnimation(OpacityProperty,dissolve);
    }

    private void MotionCoverEnded(object sender,RoutedEventArgs e)
    {
        if(!_motionOpened || sender!=_motionCurrent || _motionFading ||
            _motionCurrent is not { } current || _motionNext is not { } next)return;
        // If a UI scheduling stall skipped the freeze threshold, expose artwork,
        // not an ended video surface, while the standby decoder catches up.
        current.BeginAnimation(OpacityProperty,null);
        current.Opacity=0;
        _motionHoldingOutgoing=true;
        _motionHoldAt=Stopwatch.GetTimestamp();
        if(!_snapshot.IsPlaying || !_motionNextReady)return;
        _motionPrewarming=false;_motionPreparingSwap=true;
        next.Play();
        if(CanRevealMotionFrame(_motionNextReady,next.Position.TotalMilliseconds))
            SwapMotionCover(current,next);
    }

    private void MotionCoverFailed(object sender,ExceptionRoutedEventArgs e)
    {
        if(sender==_motionNext)
        {
            _motionNextReady=_motionPrewarming=_motionPreparingSwap=false;
            AppLogService.Current?.Warn("Artwork",$"Apple motion standby failed: {_motionCoverKey} ({e.ErrorException.Message})");
            return;
        }
        _motionCoverFailedKey=_motionCoverKey;
        AppLogService.Current?.Warn("Artwork",$"Apple motion cover could not play: {_motionCoverKey} ({e.ErrorException.Message})");
        ResetMotionCover();
    }
}