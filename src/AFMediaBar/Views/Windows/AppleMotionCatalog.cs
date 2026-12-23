using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AFMediaBar.Classes.Services;

namespace AFMediaBar.Views.Windows;

internal static partial class AppleMotionCatalog
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect=false,
        AutomaticDecompression=DecompressionMethods.All
    }) { Timeout=TimeSpan.FromSeconds(8) };
    private static readonly SemaphoreSlim CacheWriter=new(1);
    internal const long MaxCacheBytes=100_000_000;
    internal const int MaxCoverFileBytes = 10_000_000;
    private const int MaxPageBytes = 2_000_000;
    internal static string CacheFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AFMediaBar","apple-motion-pilot");

    internal static string? KeyFor(string? artist, string? album) =>
        string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(album) ? null :
        AppleMotionCoverPilot.ResolveKey(artist, album) ?? VerifiedAppleArtworkCache.Key(artist,album);

    internal static bool IsCacheKey(string value) => value is "lover" or "showgirl" ||
        value.Length == 64 && value.All(Uri.IsHexDigit);

    internal static (long Id, bool Ambiguous) SelectRelease(JsonElement results, string artist, string album, string? track)
    {
        var ids=new HashSet<long>();
        foreach (var row in results.EnumerateArray())
        {
            if (!row.TryGetProperty("collectionName", out var an) || !VerifiedAppleArtworkCache.Matches(an.GetString(),album) ||
                !row.TryGetProperty("artistName",out var ar) || !VerifiedAppleArtworkCache.Matches(ar.GetString(),artist) ||
                !row.TryGetProperty("collectionId",out var collection) || !collection.TryGetInt64(out long id) || id<=0) continue;
            if (track is not null && (!row.TryGetProperty("trackName",out var song) || !VerifiedAppleArtworkCache.Matches(song.GetString(),track))) continue;
            ids.Add(id);
        }
        return ids.Count==1 ? (ids.Single(),false) : (0,ids.Count>1);
    }

    // Only the album's first rendered video-artwork dictionary, not any related video.
    internal static Uri? ReadAlbumArtwork(string html)
    {
        foreach (var (property, detail) in new[]{("videoArtwork","motionDetailSquare"),("tallVideoArtwork","motionDetailTall")})
        {
            string token="\""+property+"\":{\"dictionary\":{\""+detail+"\"";
            int hit=html.IndexOf(token,StringComparison.Ordinal);
            if(hit<0) continue;
            int start=hit+property.Length+3;
            try
            {
                var reader=new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(html[start..Math.Min(html.Length,start+12_000)]));
                using var doc=JsonDocument.ParseValue(ref reader);
                if(doc.RootElement.TryGetProperty("dictionary",out var dict) && dict.TryGetProperty(detail,out var art) &&
                    art.TryGetProperty("video",out var video) && video.GetString() is { } raw && TryMediaUri(raw,out var found))
                    return found;
            }
            catch(JsonException) { }
        }
        return null;
    }


    internal static bool TryMediaUri(string value, out Uri? uri)
    {
        if (Uri.TryCreate(value,UriKind.Absolute,out uri) && uri.Scheme=="https" && uri.Port==443 &&
            string.IsNullOrEmpty(uri.UserInfo) && (uri.Host=="mvod.itunes.apple.com" || uri.Host.EndsWith(".mzstatic.com",StringComparison.OrdinalIgnoreCase)))
            return true;
        uri=null;return false;
    }

    internal static Uri? PickVariant(string manifest, Uri root)
    {
        if (!manifest.TrimStart().StartsWith("#EXTM3U",StringComparison.Ordinal) || Protected(manifest)) return null;
        var candidates=new List<(Uri Uri,int Side)>();
        var rows=manifest.Split('\n',StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        for(int i=0;i<rows.Length-1;i++)
        {
            var row=rows[i];
            if(!row.StartsWith("#EXT-X-STREAM-INF:",StringComparison.Ordinal)||!row.Contains("avc1",StringComparison.OrdinalIgnoreCase) ||
                rows[i+1].StartsWith('#') || !Uri.TryCreate(root,rows[i+1],out var next) ||
                !TryMediaUri(next.AbsoluteUri,out var safe)) continue;
            var shape=Resolution().Match(row);
            if(!shape.Success || !int.TryParse(shape.Groups[1].Value,out int side)) continue;
            candidates.Add((safe!,side));
        }
        return candidates.OrderBy(x=>x.Side>768).ThenBy(x=>Math.Abs(x.Side-768)).Select(x=>x.Uri).FirstOrDefault();
    }

    internal static Uri? ReadSharedMp4(string manifest, Uri root)
    {
        if (!manifest.TrimStart().StartsWith("#EXTM3U",StringComparison.Ordinal) || Protected(manifest) ||
            !manifest.Contains("#EXT-X-ENDLIST",StringComparison.Ordinal)) return null;
        var map=MapUri().Match(manifest);
        if(!map.Success || !Uri.TryCreate(root,map.Groups[1].Value,out var mp4) ||
            !TryMediaUri(mp4.AbsoluteUri,out var safe) || !mp4.AbsolutePath.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)) return null;
        var media=manifest.Split('\n',StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(x=>!x.StartsWith('#')).ToArray();
        return media.Length>0 && media.All(x=>Uri.TryCreate(root,x,out var item) && item==mp4) ? safe : null;
    }

    private static bool Protected(string text) => text.Split('\n',StringSplitOptions.TrimEntries)
        .Any(l=>(l.StartsWith("#EXT-X-KEY:",StringComparison.Ordinal) || l.StartsWith("#EXT-X-SESSION-KEY:",StringComparison.Ordinal))
            && !RiskFreeKey().IsMatch(l));

    private static bool IsAllowedHop(Uri origin,Uri uri) =>
        uri.Scheme=="https" && uri.Port==443 && string.IsNullOrEmpty(uri.UserInfo) &&
        (origin.Host==uri.Host || (TryMediaUri(origin.AbsoluteUri,out _) && TryMediaUri(uri.AbsoluteUri,out _)));

    private static async Task<byte[]?> Read(HttpClient http,Uri origin,int limit,CancellationToken ct)
    {
        for(int attempt=0;attempt<2;attempt++)
        {
            if(attempt>0)await Task.Delay(250,ct).ConfigureAwait(false);
            using var bounded=CancellationTokenSource.CreateLinkedTokenSource(ct);
            bounded.CancelAfter(TimeSpan.FromSeconds(8));
            try
            {
                var uri=origin;
                for(int redirect=0;redirect<4;redirect++)
                {
                    using var request=new HttpRequestMessage(HttpMethod.Get,uri);
                    request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
                    using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,bounded.Token).ConfigureAwait(false);
                    int status=(int)response.StatusCode;
                    if(status is 301 or 302 or 303 or 307 or 308)
                    {
                        if(response.Headers.Location is not { } location ||
                            !Uri.TryCreate(uri,location,out var next) || !IsAllowedHop(origin,next))return null;
                        uri=next;continue;
                    }
                    if(status is 408 or 429 or >=500)break;
                    if(!response.IsSuccessStatusCode || response.Content.Headers.ContentLength>limit)return null;
                    await using var stream=await response.Content.ReadAsStreamAsync(bounded.Token).ConfigureAwait(false);
                    using var output=new MemoryStream();
                    byte[] buffer=new byte[32_768];
                    while(true)
                    {
                        int got=await stream.ReadAsync(buffer,bounded.Token).ConfigureAwait(false);
                        if(got==0)return output.ToArray();
                        if(output.Length+got>limit)return null;
                        output.Write(buffer,0,got);
                    }
                }
            }
            catch(Exception e) when(!ct.IsCancellationRequested && e is (HttpRequestException or IOException or OperationCanceledException)) { }
        }
        return null;
    }

    private static async Task<string?> ReadText(HttpClient http,Uri uri,int limit,CancellationToken ct)
    {
        var bytes=await Read(http,uri,limit,ct).ConfigureAwait(false);
        return bytes is null ? null : System.Text.Encoding.UTF8.GetString(bytes);
    }

    private static readonly SemaphoreSlim LookupGate = new(1);

    internal static async Task<string?> FindAndCacheAsync(string key,string artist,string album,string title,CancellationToken ct)
    {
        if (!IsCacheKey(key)) return null;
        try
        {
            if (ResolveCachedFile(CacheFolder,key) is { } cached) return cached;
            // Both surfaces can show the same release. Recheck the shared cache
            // after waiting so concurrent opens cannot fetch the same movie twice.
            await LookupGate.WaitAsync(ct).ConfigureAwait(false);
            try { return await FindAndCacheAsync(key,artist,album,title,Http,CacheFolder,
                RegionInfo.CurrentRegion.TwoLetterISORegionName,ct).ConfigureAwait(false); }
            finally { LookupGate.Release(); }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return null; }
    }

    internal static async Task<string?> FindAndCacheAsync(string key,string artist,string album,string title,
        HttpClient http,string folder,string region,CancellationToken ct)
    {
        if(!IsCacheKey(key))return null;
        try
        {
            if(ResolveCachedFile(folder,key) is { } existing)return existing;
            string home=region.ToLowerInvariant();
            if(home.Length!=2 || !home.All(char.IsAsciiLetter))home="us";
            foreach(var store in new[]{home,"us"}.Distinct(StringComparer.Ordinal))
            {
                long id=key switch { "lover"=>1468058165L, "showgirl"=>1842897453L, _=>0 };
                if(id==0)
                {
                    foreach(var entity in new[]{"song","album"})
                    {
                        var song=entity=="song" && !string.IsNullOrWhiteSpace(title);
                        if(entity=="song"&&!song)continue;
                        var term=Uri.EscapeDataString(artist+" "+(song?title:album));
                        var query=await ReadText(http,new Uri($"https://itunes.apple.com/search?entity={entity}&country={store}&limit=50&term={term}"),300_000,ct).ConfigureAwait(false);
                        if(query is null)continue;
                        using var doc=JsonDocument.Parse(query);
                        if(!doc.RootElement.TryGetProperty("results",out var rows))continue;
                        var selected=SelectRelease(rows,artist,album,song?title:null);
                        if(selected.Ambiguous)return null;
                        id=selected.Id;
                        if(id!=0)break;
                    }
                }
                if(id==0)continue;
                var page=await ReadText(http,new Uri($"https://music.apple.com/{store}/album/{id}"),MaxPageBytes,ct).ConfigureAwait(false);
                if(page is null||ReadAlbumArtwork(page) is not { } playlist)continue;
                var master=await ReadText(http,playlist,100_000,ct).ConfigureAwait(false);
                if(master is null)continue;
                var direct=ReadSharedMp4(master,playlist);
                if(direct is null&&PickVariant(master,playlist) is { } rendition)
                {
                    var variant=await ReadText(http,rendition,100_000,ct).ConfigureAwait(false);
                    if(variant is not null)direct=ReadSharedMp4(variant,rendition);
                }
                if(direct is null)continue;
                var data=await Read(http,direct,MaxCoverFileBytes,ct).ConfigureAwait(false);
                if(data is null || data.Length<4096 || !data.AsSpan(4,4).SequenceEqual("ftyp"u8))continue;
                return await StoreAsync(folder,key,data,ct).ConfigureAwait(false);
            }
        }
        catch(Exception e) when(e is HttpRequestException or IOException or UnauthorizedAccessException or OperationCanceledException or JsonException or InvalidOperationException)
        { AppLogService.Current?.Info("Artwork",$"Apple motion resolution unavailable: {e.GetType().Name}"); }
        return null;
    }

    internal static string? ResolveCachedFile(string folder,string key)
    {
        if(!IsCacheKey(key))return null;
        var file=new FileInfo(Path.Combine(folder,key+".mp4"));
        try
        {
            if(!file.Exists || file.Length is <4096 or >MaxCoverFileBytes)return null;
            try{file.LastWriteTimeUtc=DateTime.UtcNow;}catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
            return file.FullName;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){return null;}
    }

    internal static bool MakeCacheRoom(string folder,long incoming,long limit)
    {
        var files=new DirectoryInfo(folder).EnumerateFiles("*.mp4")
            .Where(f=>IsCacheKey(Path.GetFileNameWithoutExtension(f.Name)) &&
                (f.Attributes & FileAttributes.ReparsePoint)==0).OrderBy(f=>f.LastWriteTimeUtc).ToArray();
        long used=files.Sum(f=>f.Length);
        foreach(var old in files)
        {
            if(used+incoming<=limit)return true;
            if(old.Name is "lover.mp4" or "showgirl.mp4")continue;
            long length=old.Length;
            try{old.Delete();used-=length;}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        }
        return used+incoming<=limit;
    }

    private static async Task<string?> StoreAsync(string folder,string key,byte[] data,CancellationToken ct)
    {
        await CacheWriter.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if(ResolveCachedFile(folder,key) is { } existing)return existing;
            Directory.CreateDirectory(folder);
            if(!MakeCacheRoom(folder,data.Length,MaxCacheBytes))return null;
            var path=Path.Combine(folder,key+".mp4");
            var stage=Path.Combine(folder,key+"."+Guid.NewGuid().ToString("N")+".pending");
            try
            {
                await File.WriteAllBytesAsync(stage,data,ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                File.Move(stage,path,true);
            }
            finally{if(File.Exists(stage))File.Delete(stage);}
            return path;
        }
        finally{CacheWriter.Release();}
    }

    [GeneratedRegex("\"video\":\"(https://[^\"]+?\\.m3u8)\"", RegexOptions.CultureInvariant)]
    private static partial Regex ArtworkUrl();
    [GeneratedRegex(@"RESOLUTION=(\d+)x\d+",RegexOptions.CultureInvariant)]
    private static partial Regex Resolution();
    [GeneratedRegex("#EXT-X-MAP:URI=\"([^\"]+)\"",RegexOptions.CultureInvariant)]
    private static partial Regex MapUri();
    [GeneratedRegex(@":METHOD=NONE(?:,|$)",RegexOptions.CultureInvariant)]
    private static partial Regex RiskFreeKey();
}