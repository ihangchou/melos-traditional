using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace AFMediaBar.Views.Windows;

// Normalize the composition origin of public, single-track fragmented artwork.
// Some Apple cover files include a leading presentation offset but no frames for
// that time. Windows plays the empty interval while other decoders skip it.
internal static class AppleMotionTimeline
{
    private readonly record struct Box(string Kind,int Payload,int End);

    private static bool ReadBoxes(byte[] bytes,int at,int end,List<Box> boxes)
    {
        while(at<end)
        {
            if(end-at<8 || boxes.Count>=2048)return false;
            int head=8;
            ulong size=BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(at,4));
            if(size==1)
            {
                if(end-at<16)return false;
                size=BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(at+8,8));
                head=16;
            }
            else if(size==0)size=(ulong)(end-at);
            if(size<(ulong)head || size>(ulong)(end-at))return false;
            var next=at+(int)size;
            boxes.Add(new(Encoding.ASCII.GetString(bytes,at+4,4),at+head,next));
            at=next;
        }
        return true;
    }

    private static List<Box>? Children(byte[] bytes,Box parent)
    {
        var boxes=new List<Box>();
        return ReadBoxes(bytes,parent.Payload,parent.End,boxes)?boxes:null;
    }

    private static bool One(List<Box>? boxes,string name,out Box child)
    {
        child=default;
        bool found=false;
        if(boxes is null)return false;
        foreach(var b in boxes)
        {
            if(b.Kind!=name)continue;
            if(found)return false;
            child=b;found=true;
        }
        return found;
    }

    internal static bool TryNormalize(byte[] bytes,out double removedSeconds)
    {
        removedSeconds=0;
        var top=new List<Box>();
        if(!ReadBoxes(bytes,0,bytes.Length,top)||!One(top,"ftyp",out _)||!One(top,"moov",out var movie))return false;
        var fragments=top.Where(b=>b.Kind=="moof").ToArray();
        if(fragments.Length==0)return top.Any(b=>b.Kind=="mdat"); // classic MP4, including the two original pilot covers
        var stamps=new List<(Box Box,ulong Base,int Width)>(fragments.Length);
        uint? fragmentTrack=null;
        foreach(var fragment in fragments)
        {
            if(!One(Children(bytes,fragment),"traf",out var stream))return false;
            var parts=Children(bytes,stream);
            if(!One(parts,"tfdt",out var time)||!One(parts,"tfhd",out var header)||
                !One(parts,"trun",out _)||time.End-time.Payload<8||header.End-header.Payload<8)return false;
            uint track=BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(header.Payload+4,4));
            if(track==0 || fragmentTrack.HasValue&&track!=fragmentTrack)return false;
            fragmentTrack=track;
            int version=bytes[time.Payload];
            int width=version==0?4:version==1?8:0;
            if(width==0 || time.End-time.Payload!=4+width)return false;
            ulong value=width==4 ? BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(time.Payload+4,4))
                : BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(time.Payload+4,8));
            if(stamps.Count>0 && value<=stamps[^1].Base)return false;
            stamps.Add((time,value,width));
        }
        ulong first=stamps[0].Base;
        if(first==0)return true;
        // Do not rewrite independent index/edit clocks or nonstandard files. The
        // caller keeps the static poster for unsupported offset layouts.
        if(top.Any(b=>b.Kind is "sidx" or "mfra" or "prft") ||
            top.Count(b=>b.Kind=="mdat")!=fragments.Length)return false;
        var movieChildren=Children(bytes,movie);
        if(!One(movieChildren,"trak",out var trackBox))return false;
        var headerChildren=Children(bytes,trackBox);
        if(headerChildren is null||headerChildren.Any(b=>b.Kind=="edts")||
            !One(headerChildren,"tkhd",out var tkhd)||!One(headerChildren,"mdia",out var media))return false;
        if(tkhd.End-tkhd.Payload<1)return false;
        int trackOffset=bytes[tkhd.Payload]==0?12:bytes[tkhd.Payload]==1?20:-1;
        if(trackOffset<0 || tkhd.End-tkhd.Payload<trackOffset+4||
            BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(tkhd.Payload+trackOffset,4))!=fragmentTrack)return false;
        var children=Children(bytes,media);
        if(!One(children,"hdlr",out var handler)||handler.End-handler.Payload<12||
            !bytes.AsSpan(handler.Payload+8,4).SequenceEqual("vide"u8)||!One(children,"mdhd",out var mdhd))return false;
        if(mdhd.End-mdhd.Payload<1)return false;
        int scaleOffset=bytes[mdhd.Payload]==0?12:bytes[mdhd.Payload]==1?20:-1;
        if(scaleOffset<0||mdhd.End-mdhd.Payload<scaleOffset+4)return false;
        uint scale=BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(mdhd.Payload+scaleOffset,4));
        if(scale==0)return false;
        foreach(var stamp in stamps)
        {
            var at=bytes.AsSpan(stamp.Box.Payload+4,stamp.Width);
            if(stamp.Width==4)BinaryPrimitives.WriteUInt32BigEndian(at,(uint)(stamp.Base-first));
            else BinaryPrimitives.WriteUInt64BigEndian(at,stamp.Base-first);
        }
        removedSeconds=first/(double)scale;
        return true;
    }

    internal static async Task<(bool Ready,double RemovedSeconds)> PrepareCacheAsync(string path,int limit)
    {
        string? temp=null;
        try
        {
            var file=new FileInfo(path);
            if(file.Length<8||file.Length>limit||(file.Attributes&FileAttributes.ReparsePoint)!=0)return (false,0);
            var bytes=await File.ReadAllBytesAsync(path).ConfigureAwait(false);
            if(bytes.Length>limit||!TryNormalize(bytes,out var shift))return (false,0);
            if(shift<=0)return (true,0);
            temp=path+"."+Guid.NewGuid().ToString("N")+".timeline-pending";
            await using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,32768,useAsync:true))
                await output.WriteAsync(bytes).ConfigureAwait(false);
            File.Move(temp,path,true);
            return (true,shift);
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return (false,0);
        }
        finally
        {
            if(temp is not null)
                try { if(File.Exists(temp))File.Delete(temp); }
                catch(Exception e) when(e is IOException or UnauthorizedAccessException) {}
        }
    }
}
