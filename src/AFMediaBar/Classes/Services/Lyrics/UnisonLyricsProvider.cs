using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using AFMediaBar.Classes.Abstractions;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

public sealed class UnisonLyricsProvider : ILyricsProvider
{
    private const string Host = "https://unison.betterlyrics.org";
    private static readonly HttpClient Shared = new(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        AllowAutoRedirect = false,
        UseCookies = false
    }) { MaxResponseContentBufferSize = 1024 * 1024 };
    private readonly HttpClient _client;
    public UnisonLyricsProvider() : this(Shared) { }
    internal UnisonLyricsProvider(HttpClient client) => _client = client;
    public string SourceName => LyricsSourceCatalog.Unison;

    public async Task<LyricsResult?> GetLyricsAsync(LyricsRequest request, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Artist) ||
            string.IsNullOrWhiteSpace(request.Album) || request.DurationSeconds is not double seconds ||
            !double.IsFinite(seconds) || seconds <= 0) return null;
        var query = Uri.EscapeDataString(request.Title + " " + request.Artist);
        var search = await GetDataAsync($"/lyrics/search?q={query}&limit=12", token).ConfigureAwait(false);
        if (search.ValueKind != JsonValueKind.Array) return null;
        var candidates = search.EnumerateArray()
            .Where(item => Matches(item, request) && Duration(item) is double time && Math.Abs(time - seconds) <= 2 &&
                           IsTimed(item) && Number(item, "id") is > 0)
            .OrderByDescending(item => Text(item, "syncType") == "richsync")
            .ThenBy(item => Math.Abs(Duration(item)!.Value - seconds));
        foreach (var candidate in candidates.Take(2))
        {
            token.ThrowIfCancellationRequested();
            var id = Number(candidate, "id")!.Value;
            var lyric = await GetDataAsync($"/lyrics/{id.ToString(CultureInfo.InvariantCulture)}", token).ConfigureAwait(false);
            if (Number(lyric, "id") != id || Text(lyric, "videoId") != Text(candidate, "videoId") ||
                Text(lyric, "isrc") != Text(candidate, "isrc")) continue;
            var result = Parse(request, lyric, Duration(candidate)!.Value);
            if (result is not null) return result;
        }
        return null;
    }

    internal static LyricsResult? Parse(LyricsRequest request, JsonElement item, double catalogDuration)
    {
        if (!Matches(item, request) || !IsTimed(item) ||
            request.DurationSeconds is not double duration || !double.IsFinite(duration) || duration <= 0 ||
            !double.IsFinite(catalogDuration) || Math.Abs(catalogDuration - duration) > 2 ||
            (Duration(item) is double confirmed && Math.Abs(confirmed - duration) > 2) ||
            Number(item, "id") is not int id || id <= 0 ||
            Text(item, "videoId") is not string video || !Regex.IsMatch(video, @"\A[A-Za-z0-9_-]{11}\z") ||
            !item.TryGetProperty("submitter", out var submitter) ||
            Text(submitter, "keyId") is not string curator || !Regex.IsMatch(curator, @"\A[a-fA-F0-9]{64}\z") ||
            Text(submitter, "displayName") is not string name || string.IsNullOrWhiteSpace(name) || name.Length > 120 ||
            Text(item, "lyrics") is not string raw || raw.Length is 0 or > 512000)
            return null;
        if (Text(item, "format") == "ttml")
        {
            try
            {
                using var reader = XmlReader.Create(new System.IO.StringReader(raw),
                    new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 512000 });
                while (reader.Read()) { }
            }
            catch (XmlException) { return null; }
        }
        var document = LyricsTextParser.Parse(raw, request: request, durationSeconds: duration,
            filterInfoLines: request.FilterInfoLines);
        if (document.SyncType is not (LyricsSyncType.LineSynced or LyricsSyncType.SyllableSynced or LyricsSyncType.MixedSynced) ||
            document.Lines.Count(line => !string.IsNullOrWhiteSpace(line.Text)) < 2 ||
            document.Lines.Any(line => !double.IsFinite(line.Start) || !double.IsFinite(line.End) ||
                line.Start < 0 || line.Start > duration || line.End > duration + 0.6 ||
                line.Words.Any(word => !double.IsFinite(word.Start) || !double.IsFinite(word.End) ||
                    word.Start < 0 || word.End > duration + 0.6))) return null;

        return new LyricsResult(LyricsSourceCatalog.Unison, document, document.Lines.Any(line => line.Words.Count > 1) ? 72 : 70)
        {
            TimingKey = $"Unison:{id}",
            Attribution = new LyricAttribution(name, new Uri($"{Host}/song/{video}"), new Uri($"{Host}/curator/{curator}"))
        };
    }

    private async Task<JsonElement> GetDataAsync(string path, CancellationToken token)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, Host + path);
        message.Headers.UserAgent.ParseAdd("Melos/2.0.10");
        using var response = await _client.SendAsync(message, token).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden or
            HttpStatusCode.Unauthorized or HttpStatusCode.ServiceUnavailable)
            throw new HttpRequestException("Unison is not available for this lookup.", null, response.StatusCode);
        if (!response.IsSuccessStatusCode) return default;
        using var json = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: token).ConfigureAwait(false);
        return json is not null && json.RootElement.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.True &&
               json.RootElement.TryGetProperty("data", out var data) ? data.Clone() : default;
    }

    private static bool IsTimed(JsonElement e) =>
        (Text(e, "format"), Text(e, "syncType")) is ("lrc", "linesync") or ("ttml", "linesync" or "richsync");
    private static string Normal(string s) => s.Trim().Normalize(NormalizationForm.FormKC).Replace('\u2019', '\'');
    private static bool Equal(string? a, string b) => a is not null && string.Equals(Normal(a), Normal(b), StringComparison.OrdinalIgnoreCase);
    private static bool Matches(JsonElement e, LyricsRequest r) =>
        Equal(Text(e, "song"), r.Title) && Equal(Text(e, "artist"), r.Artist) &&
        (Equal(Text(e, "album"), r.Album) ||
         (Equal(Text(e, "album"), r.Title) && Equal(r.Album, r.Title + " - Single")) ||
         (Equal(Text(e, "album"), r.Title + " - Single") && Equal(r.Album, r.Title)));
    private static string? Text(JsonElement e, string property) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() : null;
    private static int? Number(JsonElement e, string property) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var f) && f.ValueKind == JsonValueKind.Number &&
        f.TryGetInt32(out var v) ? v : null;
    private static double? Duration(JsonElement e) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty("duration", out var f) && f.ValueKind == JsonValueKind.Number &&
        f.TryGetDouble(out var v) && double.IsFinite(v) ? v : null;
}
