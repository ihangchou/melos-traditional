using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;
using AFMediaBar.Classes.Utils;

namespace AFMediaBar.Classes.Services;

// Only catalog-confirmed album art enters this cache. Never persist an unverified
// SMTC thumbnail under a release key (Apple can briefly publish the previous cover).
internal sealed class VerifiedAppleArtworkCache
{
    internal const int NativeDecodeCap=768;
    internal const int CatalogDecodeCap=1024;
    private const int DesiredMinimumSide=768;
    private const int MaxImageBytes=4_000_000;
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect=false })
        { Timeout=TimeSpan.FromSeconds(4) };

    internal static int ShortEdge(ImageSource? image) => image is BitmapSource bitmap
        ? Math.Min(bitmap.PixelWidth,bitmap.PixelHeight) : 0;

    internal static bool IsResolutionUpgrade(int currentShortEdge,int candidateShortEdge) =>
        candidateShortEdge>0 &&
        (currentShortEdge<=0 || candidateShortEdge >= currentShortEdge + Math.Max(32,(int)Math.Ceiling(currentShortEdge*.10)));

    internal static ImageSource? ChooseSharper(ImageSource? current,ImageSource? verified) =>
        verified is not null && (current is null || IsResolutionUpgrade(ShortEdge(current),ShortEdge(verified)))
            ? verified : current;
    private readonly object _gate = new();
    private readonly LruCache<string, ImageSource?> _images = new(24);
    private readonly Dictionary<string,DateTimeOffset> _attempts = new();
    private readonly HashSet<string> _pending = new();
    internal static string Key(string artist, string album) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(artist.Trim().ToUpperInvariant()+"\u001f"+album.Trim().ToUpperInvariant()))).ToLowerInvariant();
    internal static bool Matches(string? actual,string expected) =>
        !string.IsNullOrWhiteSpace(actual) && string.Equals(actual.Trim(),expected.Trim(),StringComparison.OrdinalIgnoreCase);
    private static string DirectoryPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AFMediaBar","verified-apple-artwork");
    internal ImageSource? Get(string artist,string album,string title,Action updated)
    {
        if(string.IsNullOrWhiteSpace(artist)||string.IsNullOrWhiteSpace(album))return null;
        string key=Key(artist,album);
        lock(_gate)
        {
            bool cached=_images.TryGetValue(key,out var hit);
            if(ShortEdge(hit)>=DesiredMinimumSide)return hit;
            if(!_attempts.TryGetValue(key,out var until)||until<DateTimeOffset.UtcNow)
            {
                string path=Path.Combine(DirectoryPath,key+".jpg");
                if(!cached)
                {
                    try
                    {
                        var file=new FileInfo(path);
                        if(file.Exists && file.Length is >0 and <=MaxImageBytes)
                        {
                            hit=ArtworkLoader.DecodeThumbnailBytes(File.ReadAllBytes(path),CatalogDecodeCap,false,CancellationToken.None).Image;
                            _images.Set(key,hit);
                            if(ShortEdge(hit)>=DesiredMinimumSide)return hit;
                        }
                    }
                    catch(IOException) { }
                    catch(UnauthorizedAccessException) { }
                }
                if(_attempts.Count>128)_attempts.Clear();
                _attempts[key]=DateTimeOffset.UtcNow.AddSeconds(45);
                if(_pending.Add(key))_=Task.Run(()=>LookupAsync(key,artist,album,title,updated));
            }
            return hit;
        }
    }

    internal static string? ResizeCatalogUrl(string? text,int pixels)
    {
        if(!Uri.TryCreate(text,UriKind.Absolute,out var uri) || uri.Scheme!="https" || uri.Port!=443 ||
            uri.UserInfo.Length!=0 || !uri.Host.EndsWith(".mzstatic.com",StringComparison.OrdinalIgnoreCase))return null;
        // Rewrite only the sized filename, never an unrelated path component or query string.
        string path=Regex.Replace(uri.AbsolutePath,@"(?<=/)\d{2,5}x\d{2,5}(?=bb\.(?:jpg|jpeg|png|webp)$)",
            $"{pixels}x{pixels}",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return new UriBuilder(uri) { Path=path }.Uri.AbsoluteUri;
    }

    internal static string? SelectExactAlbum(JsonElement results,string artist,string album,string? title = null,int requestedPixels=512)
    {
        var urls=new HashSet<string>(StringComparer.Ordinal);
        foreach(var item in results.EnumerateArray())
        {
            if(!item.TryGetProperty("collectionName",out var name)||!Matches(name.GetString(),album)||
               !item.TryGetProperty("artistName",out var singer)||!Matches(singer.GetString(),artist)||
               !item.TryGetProperty("artworkUrl100",out var art)) continue;
            if(title is not null && (!item.TryGetProperty("trackName",out var track) || !Matches(track.GetString(),title))) continue;
            if(ResizeCatalogUrl(art.GetString(),requestedPixels) is { } url)urls.Add(url);
        }
        return urls.Count==1?urls.Single():null;
    }
    private static async Task<string?> FindAsync(string artist, string album, string title, bool byTrack, CancellationToken token)
    {
        var term = Uri.EscapeDataString(artist+" "+(byTrack ? title : album));
        var search = $"https://itunes.apple.com/search?term={term}&entity={(byTrack ? "song" : "album")}&country=us&limit=35";
        var json = await Http.GetStringAsync(search, token).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("results", out var results)
            ? SelectExactAlbum(results, artist, album, byTrack ? title : null,CatalogDecodeCap) : null;
    }

    private static async Task<byte[]?> ReadCoverAsync(string url,CancellationToken token)
    {
        using var reply=await Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        if(!reply.IsSuccessStatusCode || reply.Content.Headers.ContentLength>MaxImageBytes)return null;
        await using var input=await reply.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var buffer=new MemoryStream();
        byte[] chunk=new byte[32*1024];
        while(true)
        {
            int count=await input.ReadAsync(chunk,token).ConfigureAwait(false);
            if(count==0)return buffer.ToArray();
            if(buffer.Length+count>MaxImageBytes)return null;
            buffer.Write(chunk,0,count);
        }
    }

    private async Task LookupAsync(string key,string artist,string album,string title,Action updated)
    {
        var timer=Stopwatch.StartNew();
        try
        {
            // Verify the actual edition before upgrading. Track search is an exact-metadata
            // fallback, never a fuzzy match or an image from another edition.
            for(int attempt=0;attempt<3;attempt++)
            {
                try
                {
                    bool byTrack=attempt==1 && !string.IsNullOrWhiteSpace(title);
                    using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(8));
                    var url=await FindAsync(artist,album,title,byTrack,deadline.Token).ConfigureAwait(false);
                    if(url is null)continue;
                    foreach(var candidate in new[] {url,ResizeCatalogUrl(url,768),ResizeCatalogUrl(url,512)}
                        .OfType<string>().Distinct(StringComparer.Ordinal))
                    {
                        var bytes=await ReadCoverAsync(candidate,deadline.Token).ConfigureAwait(false);
                        if(bytes is null || bytes.Length==0)continue;
                        var image=ArtworkLoader.DecodeThumbnailBytes(bytes,CatalogDecodeCap,false,deadline.Token).Image;
                        if(image is null)continue;
                        lock(_gate)
                        {
                            _attempts[key]=DateTimeOffset.UtcNow.AddMinutes(10);
                            _images.TryGetValue(key,out var previous);
                            if(!ReferenceEquals(ChooseSharper(previous,image),image))return;
                            _images.Set(key,image);
                        }
                        try
                        {
                            Directory.CreateDirectory(DirectoryPath);
                            string path=Path.Combine(DirectoryPath,key+".jpg");
                            string stage=Path.Combine(DirectoryPath,key+"."+Guid.NewGuid().ToString("N")+".pending");
                            try{File.WriteAllBytes(stage,bytes);File.Move(stage,path,overwrite:true);}
                            finally{if(File.Exists(stage))File.Delete(stage);}
                        }
                        catch(IOException) { }
                        catch(UnauthorizedAccessException) { }
                        AppLogService.Current?.Info("Artwork",$"Verified Apple artwork: {ShortEdge(image)} px ({timer.Elapsed.TotalMilliseconds:0} ms)");
                        updated();
                        return;
                    }
                }
                catch(HttpRequestException)
                { await Task.Delay(TimeSpan.FromMilliseconds(350*(attempt+1))).ConfigureAwait(false); }
                catch(OperationCanceledException) { }
                catch(JsonException) { }
            }
        }
        finally { lock(_gate)_pending.Remove(key); }
    }
}