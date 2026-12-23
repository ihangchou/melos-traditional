using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

internal static partial class CantoneseLyricsPolicy
{
    // Conventional written Han text is shared by Cantonese and Mandarin.
    // Require a pronunciation tag, a verified recording, or strong spoken
    // Cantonese evidence. Never infer language from script, singer, or region.
    private const string CantoneseCharacters="佢哋嘅喺咗咩冇唔喎啱嗰嗱㗎嚟";
    // Highly distinctive Cantonese markers can identify sparse colloquial lyrics;
    // ordinary Han words and regional spellings do not meet this threshold.
    private const string StrongCharacters = "佢哋嘅喺咗冇唔喎啱嘢嗰啲㗎嚟";
    private const string ColloquialTokens="係咪|點解|咁樣|冇得|仲未|嘢食|返嚟|瞓覺|唔該|畀我|畀你|啲嘢|而家";

    private static string Name(string? text) => (text ?? "").Trim().Normalize(System.Text.NormalizationForm.FormKC).ToLowerInvariant()
        .Replace('’', '\'').Replace("…", "...", StringComparison.Ordinal);
    private static bool IsEason(string? artist) => Name(artist) is "eason chan" or "陳奕迅" or "陈奕迅";
    private static bool IsGettingReady(string? album) => Name(album) is "getting ready" or "準備中" or "准备中";
    private static bool IsUnconditional(string? title) => Name(title) is "unconditional" or "無條件" or "无条件";
    private static bool IsDuo(string? artist) => IsEason(artist) || Name(artist) is
        "eason chan & eason and the duo band" or "eason and the duo band" or
        "陳奕迅 & eason and the duo band" or "陈奕迅 & eason and the duo band";
    private static bool IsLoveAlbum(string? album) => Name(album) is "l.o.v.e." or "l.o.v.e";
    private static bool IsAllAboutLove(string? title) => Name(title) is "all about love" or "與你常在" or "与你常在";
    private static bool IsCantoneseDuoRecording(LyricsRequest request) =>
        IsDuo(request.Artist) && IsLoveAlbum(request.Album) && IsAllAboutLove(request.Title);

    // Apple Music 542593700 is the original Cantonese release; the HKSAR
    // initiative and official artist video also identify the title as 陪我講.
    private static bool IsShallWeTalk(LyricsRequest request) => IsEason(request.Artist) &&
        Name(request.Album)=="shall we dance? shall we talk!" && Name(request.Title) is "shall we talk" or "陪我講" or "陪我讲";

    internal static LyricsRequest Localize(LyricsRequest request)
    {
        var title = Name(request.Title);
        if (IsShallWeTalk(request)) return request with {Title="陪我講",Artist="陳奕迅"};
        if (IsEason(request.Artist) && IsGettingReady(request.Album) && IsUnconditional(request.Title))
            return request with { Title = "無條件", Artist = "陳奕迅", Album = "準備中" };
        if (IsCantoneseDuoRecording(request))
            return request with { Title = "與你常在", Artist = "陳奕迅", Album = "L.O.V.E." };
        if (IsEason(request.Artist) && title is "最佳損友" or "最佳损友" or "粵語殘片" or "粤语残片")
            return request with { Title = title is "最佳損友" or "最佳损友" ? "最佳損友" : "粵語殘片", Artist = "陳奕迅" };
        return request;
    }

    // Match verified recordings, not all songs by an artist. Keep the mixed-language
    // second edition of What's Going On and L.O.V.E. scoped to individual tracks.
    // Apple Music release/track IDs: 1442912707, 1720091387, 1443345687,
    // 1422674966, 1441520413 (the last is also confirmed by official video q6zTYlWxak8).
    // Apple Music song IDs, not artist/album genres. Matched against the named
    // recordings in the public catalogue, including the Cantonese/Mandarin pair.
    internal static string? CatalogLanguage(long trackId) => trackId switch
    {
        // Night Flight, Thousand Songs, Boundless Oceans, Wedding Invitation Street, Next Year Today.
        1443008807 or 1543368867 or 1443372950 or 1443368174 or 1731075044 or 1443375435 or
        1443434988 or 1444120123 or 1442710548 or 1543369133 or 1464656985 or 1443368173 or
        540088144 or 79668657 or 1722083721 or 201927607 or 1443655397 or 667921833 or 547021410 => "yue",
        542922095 or 667921994 => "cmn", // 十年
        _ => null
    };

    // Windows SMTC often exposes title/artist/release but no ID. Accept only
    // known title-and-artist pairs on identified releases, not a singer-wide rule.
    private static bool IsKnownReleaseTrack(LyricsRequest request)
    {
        var title = Name(request.Title);
        var artist = Name(request.Artist);
        var album = Name(request.Album);
        if (artist is "priscilla chan" or "陳慧嫻" or "陈慧娴")
            return (title is "夜機" or "夜机" or "千千闋歌" or "千千阕歌") &&
                album is "永遠是你的朋友" or "永远是你的朋友" or "永遠是你的陳慧嫻" or "永远是你的陈慧娴" or
                    "真經典: 陳慧嫻" or "真经典: 陈慧娴" or "陳慧嫻金曲精選" or "陈慧娴金曲精选" or
                    "環球2000超巨星系列: 陳慧嫻" or "陳慧嫻 32 首選";
        if (artist is "kay tse" or "謝安琪" or "谢安琪")
            return (title is "囍帖街" or "喜帖街") && album == "binary";
        return artist == "beyond" && (title is "海闊天空" or "海阔天空") &&
            album is "樂與怒" or "乐与怒" or "rock'n'roll" or "rock & roll" or
                "華納極品音色系列(特別版)" or "warner 23rd anniversary greatest hits: beyond" or
                "華納廿三週年紀念精選系列: 華納群星";
    }

    private static bool IsVerifiedCatalog(LyricsRequest request)
    {
        if (IsCantoneseDuoRecording(request) || IsShallWeTalk(request) || IsKnownReleaseTrack(request)) return true;
        if (!IsEason(request.Artist)) return false;
        var title = Name(request.Title);
        var album = Name(request.Album);
        if (IsGettingReady(album) || album is "life continues" or "life continues..." ||
            album is "what's going on...?" or "what's going on...? (remastered 2019)")
            return true;
        return title is "富士山下" or "陀飛輪" or "陀飞轮" or "明年今日" or
            "最佳損友" or "最佳损友" or "粵語殘片" or "粤语残片" or
            "落花流水" or "夕陽無限好" or "夕阳无限好" or "人來人往" or "人来人往" or
            "裙下之臣" or "最後的嬉皮士" or "最后的嬉皮士" or "白玫瑰" or
            "黑擇明" or "黑择明" or "心深傷透" or "心深伤透" or "天公地道";
    }

    internal static LyricDocument Mark(LyricDocument doc,LyricsRequest request)
    {
        if (doc.Lines.Count == 0) return doc;
        var evidence = Name(request.Title) + " " + Name(request.Album);
        var catalogLanguage = CatalogLanguage(request.AppleCatalogTrackId);
        // A labelled Mandarin recording must never receive generated Jyutping.
        if (catalogLanguage == "cmn" || MandarinLabel().IsMatch(evidence))
            return doc.PronunciationLanguage == "yue" ? doc with { PronunciationLanguage = "cmn" } : doc;
        if (doc.PronunciationLanguage is "yue" or "cmn") return doc;
        bool explicitRecording = catalogLanguage == "yue" || IsVerifiedCatalog(request) || CantoneseLabel().IsMatch(evidence);
        if (explicitRecording && !doc.Lines.Any(line =>
            LocalizedLyricTypography.HasHan(line.Text) && LocalizedLyricTypography.Detect(line.Text).Length == 0))
            return doc;
        if (!explicitRecording)
        {
            var lines=doc.Lines.Select(l=>l.Text).Distinct(StringComparer.Ordinal).Take(160).ToArray();
            if(lines.Any(l=>LocalizedLyricTypography.Detect(l).Length>0))return doc;
            var types=new HashSet<string>(StringComparer.Ordinal);
            var strongTypes = new HashSet<char>();
            int linesHit=0, strongLines=0;
            foreach(string text in lines)
            {
                var markers = text.Where(StrongCharacters.Contains).ToArray();
                if (markers.Length != 0)
                {
                    strongTypes.UnionWith(markers);
                    strongLines++;
                }
                int count=types.Count;
                foreach(var character in text)
                    if(CantoneseCharacters.Contains(character))types.Add(character.ToString());
                foreach(Match token in Spoken().Matches(text))types.Add(token.Value);
                if (markers.Length != 0 || count != types.Count || text.Any(c => CantoneseCharacters.Contains(c)) || Spoken().IsMatch(text))
                    linesHit++;
            }
            if (linesHit < 2 || (types.Count < 3 && (strongTypes.Count < 2 || strongLines < 2))) return doc;
        }
        return doc with {PronunciationLanguage="yue"};
    }

    private static string? StandardTag(string? value)
    {
        var code=Name(value).Replace('_','-');
        if(code is "cantonese" or "粤语" or "粵語" or "廣東話" or "广东话" ||
            code=="yue" || code.StartsWith("yue-",StringComparison.Ordinal) ||
            code=="zh-yue" || code.StartsWith("zh-yue-",StringComparison.Ordinal)) return "yue";
        if(code is "cmn" or "mandarin" or "普通話" or "普通话" or "國語" or "国语" ||
            code.StartsWith("cmn-",StringComparison.Ordinal) ||
            code.StartsWith("zh-cmn",StringComparison.Ordinal)) return "cmn";
        return null; // zh, zh-HK and zh-Hant are not proof of pronunciation
    }

    internal static string? ReadSourceLanguage(string? body,string format)
    {
        if(string.IsNullOrWhiteSpace(body))return null;
        if(body.AsSpan().TrimStart().StartsWith("<",StringComparison.Ordinal))
        {
            if(!format.Contains("TTML",StringComparison.OrdinalIgnoreCase))return null;
            try
            {
                using var xml=XmlReader.Create(new StringReader(body),new XmlReaderSettings
                {
                    DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null, MaxCharactersInDocument=2_000_000
                });
                if (xml.MoveToContent()==XmlNodeType.Element && xml.LocalName=="tt")
                    return StandardTag(xml.GetAttribute("lang","http://www.w3.org/XML/1998/namespace"));
            }
            catch(XmlException){}
            return null;
        }
        return StandardTag(HeaderTag().Match(body[..Math.Min(4096,body.Length)]).Groups[1].Value);
    }

    [GeneratedRegex(@"(?m)^\s*\[(?:la|lang|language):([^\]\r\n]{1,32})\]\s*(?:\r?$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex HeaderTag();
    [GeneratedRegex(@"\b(?:cantonese|yue)(?:\s+version)?\b|粵語版|粤语版|廣東話版|广东话版|粵語原版|粤语原版",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex CantoneseLabel();
    [GeneratedRegex(@"\bmandarin\b|國語版|国语版|普通話版|普通话版",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex MandarinLabel();
    [GeneratedRegex(ColloquialTokens,RegexOptions.CultureInvariant)]
    private static partial Regex Spoken();
}
