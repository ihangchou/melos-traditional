using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

/// <summary>Find a Chinese catalogue title only when the public Apple entries identify the same recording.</summary>
internal static partial class AppleChineseTitleLookup
{
    internal sealed record Song(long Id,long ArtistId,long AlbumId,int DurationMs,string Title,string Artist,string Album,string Genre);
    private sealed record CacheEntry(LyricsRequest? Localized,DateTimeOffset Until);
    private static readonly ConcurrentDictionary<string,CacheEntry> Cache = new(StringComparer.Ordinal);
    private static readonly HttpClient Http = new(new HttpClientHandler {AllowAutoRedirect=false}) {Timeout=Timeout.InfiniteTimeSpan};
    private static readonly string[] LookupStores=["tw","hk","cn"];
    private static readonly string[] SearchStores=["us","hk"];
    private static readonly TimeSpan Budget=TimeSpan.FromMilliseconds(1800);

    internal static bool MayLookup(LyricsRequest key) =>
        key.SourceAppId?.Contains("AppleMusic",StringComparison.OrdinalIgnoreCase)==true &&
        key.Title.Length is >0 and <=160 && key.Artist.Length is >0 and <=160 && key.Album.Length is >0 and <=180 &&
        !LocalizedLyricTypography.HasHan(key.Title) && LocalizedLyricTypography.Detect(key.Title).Length==0 &&
        key.Title.Any(char.IsAsciiLetter) && key.DurationSeconds is >=10 and <3600;

    private static string CompareKey(string value) => value.Normalize(System.Text.NormalizationForm.FormKC)
        .Trim().Replace('’','\'').ToUpperInvariant();

    private static string ArtistKey(string value) => CompareKey(LyricsSearch.CleanArtist(value));
    private static bool ChineseGenre(string genre) =>
        genre.Contains("mandopop",StringComparison.OrdinalIgnoreCase) ||
        genre.Contains("cantopop",StringComparison.OrdinalIgnoreCase) ||
        genre.Contains("華語流行",StringComparison.Ordinal) || genre.Contains("华语流行",StringComparison.Ordinal) ||
        genre.Contains("粵語流行",StringComparison.Ordinal) || genre.Contains("粤语流行",StringComparison.Ordinal) ||
        genre.Contains("國語流行",StringComparison.Ordinal) || genre.Contains("国语流行",StringComparison.Ordinal);

    internal static Song? Identify(LyricsRequest key,IEnumerable<Song> hits)
    {
        if (key.DurationSeconds is not >=10) return null;
        var rows=hits.Where(x=>x.Id>0 && x.ArtistId>0 && x.AlbumId>0 && x.DurationMs>0 &&
            Math.Abs(x.DurationMs-key.DurationSeconds.Value*1000)<=1700d &&
            CompareKey(x.Title)==CompareKey(key.Title) && ArtistKey(x.Artist)==ArtistKey(key.Artist) &&
            CompareKey(x.Album)==CompareKey(key.Album)).DistinctBy(x=>x.Id).Take(2).ToArray();
        return rows.Length==1 && ChineseGenre(rows[0].Genre) ? rows[0] : null;
    }

    internal static LyricsRequest? LocalizedRecording(LyricsRequest key,Song original,IEnumerable<Song> localized)
    {
        var same=localized.Where(x=>x.Id==original.Id && x.ArtistId==original.ArtistId && x.AlbumId==original.AlbumId &&
            Math.Abs((long)x.DurationMs-original.DurationMs)<=1200L &&
            ChineseOriginalLyricsPolicy.IsChineseTitle(x.Title)).ToArray();
        if (same.Length==0) return null;
        // Results are in storefront priority order (Traditional Chinese first), and
        // share the immutable track and release IDs. Do not merge unrelated IDs.
        var item=same[0];
        return key with {Title=item.Title,Artist=item.Artist.Length>0?item.Artist:key.Artist,
            Album=item.Album.Length>0?item.Album:key.Album,RequireChineseOriginal=true,AppleCatalogTrackId=original.Id};
    }

    internal static Task<LyricsRequest?> FindAsync(LyricsRequest key,CancellationToken token) =>
        FindAsync(key,ReadAsync,token,useCache:true);

    internal static async Task<LyricsRequest?> FindAsync(LyricsRequest key,
        Func<Uri,CancellationToken,Task<IReadOnlyList<Song>>> read,CancellationToken token,bool useCache=false)
    {
        token.ThrowIfCancellationRequested();
        if (!MayLookup(key)) return null;
        var identity=string.Join('\u001f',CompareKey(key.Title),ArtistKey(key.Artist),CompareKey(key.Album),
            ((int)Math.Round(key.DurationSeconds!.Value)).ToString(System.Globalization.CultureInfo.InvariantCulture));
        var now=DateTimeOffset.UtcNow;
        if(useCache && Cache.TryGetValue(identity,out var cached) && cached.Until>now)
            return cached.Localized is { } found
                ? key with {Title=found.Title,Artist=found.Artist,Album=found.Album,RequireChineseOriginal=found.RequireChineseOriginal,AppleCatalogTrackId=found.AppleCatalogTrackId}
                : null;
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(Budget);
        var ct=deadline.Token;
        LyricsRequest? result=null;
        try
        {
            var term=Uri.EscapeDataString(LyricsSearch.CleanArtist(key.Artist)+" "+key.Title);
            var search=await Task.WhenAll(SearchStores.Select(country=>Read($"search?term={term}&entity=song&country={country}&limit=16"))).WaitAsync(ct).ConfigureAwait(false);
            if(Identify(key,search.SelectMany(x=>x)) is { } known)
            {
                var translations=await Task.WhenAll(LookupStores.Select(country=>Read($"lookup?id={known.Id}&country={country}"))).WaitAsync(ct).ConfigureAwait(false);
                result=LocalizedRecording(key,known,translations.SelectMany(x=>x))
                    ?? (CantoneseLyricsPolicy.CatalogLanguage(known.Id) is not null
                        ? key with { AppleCatalogTrackId = known.Id } : null);
            }
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested) { }
        token.ThrowIfCancellationRequested();
        if(useCache)
        {
            if(Cache.Count>=256) foreach(var old in Cache.OrderBy(x=>x.Value.Until).Take(64)) Cache.TryRemove(old.Key,out _);
            Cache[identity]=new(result,now.Add(result is null?TimeSpan.FromMinutes(10):TimeSpan.FromHours(12)));
        }
        return result;

        async Task<IReadOnlyList<Song>> Read(string query)
        {
            using var call=CancellationTokenSource.CreateLinkedTokenSource(ct);
            call.CancelAfter(TimeSpan.FromMilliseconds(820));
            try{return await read(new Uri("https://itunes.apple.com/"+query),call.Token).WaitAsync(call.Token).ConfigureAwait(false);}
            catch(Exception e) when(e is HttpRequestException or IOException or JsonException or OperationCanceledException or InvalidOperationException){return Array.Empty<Song>();}
        }
    }

    private static async Task<IReadOnlyList<Song>> ReadAsync(Uri uri,CancellationToken ct)
    {
        using var response=await Http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
        if(!response.IsSuccessStatusCode || response.Content.Headers.ContentLength is >256000) return Array.Empty<Song>();
        await using var stream=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer=new MemoryStream();
        var bytes=new byte[16384];
        while(true)
        {
            var count=await stream.ReadAsync(bytes,ct).ConfigureAwait(false);
            if(count==0) break;
            if(buffer.Length+count>256000) return Array.Empty<Song>();
            buffer.Write(bytes,0,count);
        }
        using var doc=JsonDocument.Parse(buffer.ToArray());
        if(!doc.RootElement.TryGetProperty("results",out var rows) || rows.ValueKind!=JsonValueKind.Array) return Array.Empty<Song>();
        return rows.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.Object)
            .Select(x=>new Song(Number(x,"trackId"),Number(x,"artistId"),Number(x,"collectionId"),
                (int)Math.Clamp(Number(x,"trackTimeMillis"),0,int.MaxValue),String(x,"trackName"),
                String(x,"artistName"),String(x,"collectionName"),String(x,"primaryGenreName")))
            .Where(x=>x.Id>0 && x.Title.Length>0).ToArray();
    }

    private static string String(JsonElement row,string name) =>
        row.TryGetProperty(name,out var x) && x.ValueKind==JsonValueKind.String ? x.GetString()??"" : "";
    private static long Number(JsonElement row,string name) =>
        row.TryGetProperty(name,out var x) && x.ValueKind==JsonValueKind.Number && x.TryGetInt64(out var value)?value:0;
}