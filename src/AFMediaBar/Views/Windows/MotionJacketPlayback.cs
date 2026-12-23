using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Utils;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Views.Windows;

internal sealed class MotionJacketPlayback : IDisposable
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

    private readonly MediaElement _front, _back;
    private readonly Action<bool> _showMotion;
    private readonly string _surface;
    private MediaSnapshot _snapshot = MediaSnapshot.Disconnected;
    private bool _disposed;

    internal MotionJacketPlayback(MediaElement front, MediaElement back, string surface, Action<bool> showMotion)
    {
        _front=front; _back=back; _surface=surface; _showMotion=showMotion;
        foreach(var player in new[]{front,back})
        {
            player.MediaOpened+=MotionCoverOpened;
            player.MediaEnded+=MotionCoverEnded;
            player.MediaFailed+=MotionCoverFailed;
        }
    }

    internal void Sync(MediaSnapshot snapshot, bool enabled)
    {
        if(_disposed)return;
        _snapshot=snapshot;
        var album=snapshot.AppleAlbumTitle;
        var artist=snapshot.AppleAlbumArtist ?? snapshot.Artist;
        var desired=PickMotionCoverKey(enabled && snapshot.IsConnected,
            NativeMediaTransport.IsAppleMusic(snapshot.SourceId),artist,album);
        if(!string.Equals(desired,_motionCoverKey,StringComparison.Ordinal))
        {
            ResetMotionCover();
            _motionCoverKey=desired;
        }
        if(desired is not null && _motionCoverFailedKey!=desired &&
            !string.IsNullOrWhiteSpace(album) && !string.IsNullOrWhiteSpace(artist) &&
            CanFetchMotionCover(_snapshot.IsPlaying,_motionCurrent is not null || _motionPreparingFile,_motionCoverLookup is not null,
                !_motionLookupRetry.TryGetValue(desired,out var retry) || retry<=DateTimeOffset.UtcNow))
        {
            if(_motionLookupRetry.Count>128)_motionLookupRetry.Clear();
            _motionLookupRetry[desired]=DateTimeOffset.UtcNow.AddMinutes(3);
            if (AppleMotionCoverPilot.ResolveLocalFile(desired) is { } path)
            {
                _motionLookupRetry.Remove(desired);
                _=OpenMotionCoverAsync(desired,path);
                return;
            }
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
        string? path=null;
        try { path=await AppleMotionCatalog.FindAndCacheAsync(key,artist,album,title,token).ConfigureAwait(false); }
        catch (Exception error) when (error is System.IO.IOException or InvalidOperationException or System.Net.Http.HttpRequestException)
        {
            AppLogService.Current?.Warn("Artwork",$"Motion cover lookup ended: {error.Message}");
        }
        if (_front.Dispatcher.HasShutdownStarted) return;
        await _front.Dispatcher.InvokeAsync(() =>
        {
            if(!ReferenceEquals(_motionCoverLookup,lookup))return;
            _motionCoverLookup=null;
            lookup.Dispose();
            if (!token.IsCancellationRequested && !_disposed && _motionCoverKey == key && path is not null)
            {
                _motionLookupRetry.Remove(key);
                _=OpenMotionCoverAsync(key,path);
            }
        });
    }

    private async Task OpenMotionCoverAsync(string key,string path)
    {
        if(_motionPreparingFile||_motionCurrent is not null)return;
        _motionPreparingFile=true;
        var generation=_motionVersion;
        var result=await AppleMotionTimeline.PrepareCacheAsync(path,AppleMotionCatalog.MaxCoverFileBytes).ConfigureAwait(false);
        if (_front.Dispatcher.HasShutdownStarted) return;
        await _front.Dispatcher.InvokeAsync(() =>
        {
            if(generation!=_motionVersion||_disposed||_motionCoverKey!=key)return;
            _motionPreparingFile=false;
            if(!result.Ready)
            {
                FallBackToStaticArtwork("could not validate the cover timeline");
                return;
            }
            if(result.RemovedSeconds>0)
                AppLogService.Current?.Info("Artwork",$"Rebased Apple motion cover timeline by {result.RemovedSeconds:F3} seconds: {key}");
            AppLogService.Current?.Info("Artwork",$"Opening Apple motion cover on {_surface}: {key}");
            _motionCurrent=_front; _motionNext=_back;
            Panel.SetZIndex(_motionCurrent,1); Panel.SetZIndex(_motionNext,0);
            _motionSource=new Uri(path,UriKind.Absolute);
            _motionOpenedAt=Stopwatch.GetTimestamp();
            StartMotionClock();
            _motionCurrent.Source=_motionNext.Source=_motionSource;
            _motionCurrent.Play(); _motionNext.Play();
        });
    }

    private void ResetMotionCover()
    {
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
        foreach(var player in new[]{_front,_back})
        {
            player.BeginAnimation(UIElement.OpacityProperty,null);
            player.Opacity=0;player.Close();player.Source=null;
        }
        if(hadMotion)_showMotion(false);
    }

    private void MotionCoverOpened(object sender,RoutedEventArgs e)
    {
        if(_disposed||_motionCoverKey is null||sender is not MediaElement { HasVideo:true,Source:not null } player)return;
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
        current.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(160)));
        _showMotion(true);
        AppLogService.Current?.Info("Artwork",$"Opened Apple motion cover on {_surface} after first-frame progress: {_motionCoverKey} ({current.NaturalVideoWidth}x{current.NaturalVideoHeight}, playing={_snapshot.IsPlaying})");
    }

    internal void Tick()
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
            next.BeginAnimation(UIElement.OpacityProperty,null);
            old.BeginAnimation(UIElement.OpacityProperty,null);
            old.Opacity=0;
            _motionCurrent=next;_motionNext=old;_motionFading=false;_motionHoldingOutgoing=false;
            _motionHoldAt=0;
            StartMotionClock();
            _motionNextReady=false;_motionPrewarming=false;
            old.Close();old.Source=null;
            // Reopen the spent decoder rather than seeking its exhausted
            // fragmented MP4 stream to zero and accepting a stale position.
            _front.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(() =>
            {
                if(gen!=_motionVersion || _disposed || _motionNext!=old || _motionSource is null)return;
                old.Source=_motionSource;
                old.Play();
            }));
            if(!_snapshot.IsPlaying)next.Pause();
            AppLogService.Current?.Info("Artwork",$"Apple motion cover loop handed off while outgoing frame was held: {_motionCoverKey}");
        };
        next.BeginAnimation(UIElement.OpacityProperty,dissolve);
    }

    private void MotionCoverEnded(object sender,RoutedEventArgs e)
    {
        if(!_motionOpened || sender!=_motionCurrent || _motionFading ||
            _motionCurrent is not { } current || _motionNext is not { } next)return;
        // If a UI scheduling stall skipped the freeze threshold, expose artwork,
        // not an ended video surface, while the standby decoder catches up.
        current.BeginAnimation(UIElement.OpacityProperty,null);
        current.Opacity=0;
        _motionHoldingOutgoing=true;
        _motionHoldAt=Stopwatch.GetTimestamp();
        if(!_snapshot.IsPlaying || !_motionNextReady)return;
        _motionPrewarming=false;_motionPreparingSwap=true;
        next.Play();
        if(CanRevealMotionFrame(_motionNextReady,next.Position.TotalMilliseconds))
            SwapMotionCover(current,next);
    }

    private void MotionCoverFailed(object? sender,ExceptionRoutedEventArgs e)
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
    public void Dispose()
    {
        if(_disposed)return;
        _disposed=true;
        foreach(var player in new[]{_front,_back})
        {
            player.MediaOpened-=MotionCoverOpened;
            player.MediaEnded-=MotionCoverEnded;
            player.MediaFailed-=MotionCoverFailed;
        }
        ResetMotionCover();
    }
}