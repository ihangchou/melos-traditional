using AFMediaBar.Classes.Models;
namespace AFMediaBar.Classes.Services.Lyrics;
internal sealed class ManualLyricBrowse
{
    private LyricDocument? _document;
    private int _index=-1;
    private DateTimeOffset _until;
    private LyricDocument? _wheelDocument;
    private int _wheelRemainder;
    private DateTimeOffset _wheelAt;

    internal int WheelSteps(LyricDocument doc, int delta, DateTimeOffset now)
    {
        if (!ReferenceEquals(doc, _wheelDocument) || now - _wheelAt > IdleDelay ||
            _wheelRemainder != 0 && Math.Sign(_wheelRemainder) == Math.Sign(delta))
            _wheelRemainder = 0;
        _wheelDocument = doc;
        _wheelAt = now;
        if (ReferenceEquals(_document, doc) && _index >= 0 && doc.SyncType != LyricsSyncType.Unsynced)
            _until = now + IdleDelay;
        int total = _wheelRemainder - Math.Clamp(delta, -1200, 1200);
        _wheelRemainder = total % 120;
        return total / 120;
    }
    internal static readonly TimeSpan IdleDelay=TimeSpan.FromSeconds(6);
    internal TimeSpan Remaining(LyricDocument? doc,DateTimeOffset now)=>
        _document is not null&&ReferenceEquals(_document,doc)&&_index>=0&&_until>now?_until-now:TimeSpan.Zero;
        internal LyricLine? Current(LyricDocument? doc,DateTimeOffset now)=>Current(doc,now,out _);
    internal LyricLine? Current(LyricDocument? doc,DateTimeOffset now,out bool returned)
    {
        returned=false;
        if(!ReferenceEquals(doc,_document)||doc is null||_index<0||_index>=doc.Lines.Count)
        {
            _document=null; _index=-1; _until=default; return null;
        }
        if(doc.SyncType!=LyricsSyncType.Unsynced && now>=_until){returned=true;Reset();return null;}
        return doc.Lines[_index];
    }
    internal bool Move(LyricDocument doc,double playback,int steps,DateTimeOffset now)
    {
        var indexes=Enumerable.Range(0,doc.Lines.Count).Where(i=>!string.IsNullOrWhiteSpace(doc.Lines[i].Text)).ToArray();
        if(indexes.Length==0||steps==0)return false;
        var existing=Current(doc,now);
        int current=existing is not null?_index:doc.SyncType==LyricsSyncType.Unsynced?indexes[0]:LyricLineIndexPolicy.FindIndex(doc.Lines,playback);
        int index=Array.FindLastIndex(indexes,i=>i<=current);
        _index=indexes[Math.Clamp(index+steps,0,indexes.Length-1)];
        _document=doc;_until=doc.SyncType==LyricsSyncType.Unsynced ? default : now+IdleDelay;return true;
    }
    internal void Reset(){_document=null;_index=-1;_until=default; ResetWheel();}
    private void ResetWheel(){_wheelDocument=null;_wheelRemainder=0;_wheelAt=default;}
}