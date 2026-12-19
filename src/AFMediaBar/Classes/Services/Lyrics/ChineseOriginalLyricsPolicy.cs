using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

internal static class ChineseOriginalLyricsPolicy
{
    private static string Key(string? text) => (text ?? "").Trim().Normalize().ToLowerInvariant().Replace('’', '\'');

    internal static bool IsChineseTitle(string? title) =>
        LocalizedLyricTypography.HasHan(title) && LocalizedLyricTypography.Detect(title).Length == 0;

    private static readonly System.Text.RegularExpressions.Regex Bilingual = new(
        @"^(?<primary>[^()（）]{1,100})\s*[(（](?<alternate>[^()（）]{1,100})[)）]$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    private static readonly System.Text.RegularExpressions.Regex EditionOrCredit = new(
        @"\b(?:live|remix|version|acoustic|instrumental|karaoke|feat|ft|cover|remaster|edit|ver)\b|版|現場|现场|伴奏|翻唱|主題|主题|插曲|片尾|片頭|片头|電影|电影|合作|同唱|收錄|收录",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // Bilingual title fields are already first-party metadata; never translate an
    // English title or remove a suffix that identifies a different recording.
    internal static LyricsRequest PreferExplicitChineseTitle(LyricsRequest request)
    {
        if (request.RequireJapaneseOriginal || LocalizedLyricTypography.Detect(request.Title).Length!=0) return request;
        var match=Bilingual.Match(request.Title.Trim());
        if (!match.Success) return request;
        string left=match.Groups["primary"].Value.Trim(),right=match.Groups["alternate"].Value.Trim();
        if(EditionOrCredit.IsMatch(left)||EditionOrCredit.IsMatch(right)) return request;
        bool zhLeft=IsChineseTitle(left),zhRight=IsChineseTitle(right);
        if(zhLeft==zhRight) return request;
        var latin=zhLeft?right:left;
        var han=zhLeft?left:right;
        if(!latin.Any(char.IsAsciiLetter)||han.Count(c=>c is >= '\u3400' and <= '\u9fff')<2) return request;
        return request with {Title=han,RequireChineseOriginal=true};
    }

    // JVR independently lists both columns for this release under the same album:
    // https://www.jvrmusic.com/artist/gallery/detail/2037128764168736768?type=album
    private static readonly Dictionary<string,string> JvrChildren = new(StringComparer.Ordinal)
    {
        ["children of the sun"]="太陽之子", ["sicily"]="西西里", ["the day it rained"]="那天下雨了",
        ["the girl from hunan"]="湘女多情", ["who cares"]="誰稀罕", ["aurora in july"]="七月的極光",
        ["aegean sea"]="愛琴海", ["saint"]="聖徒", ["my daughter, your highness"]="女兒殿下",
        ["gold rush town"]="淘金小鎮", ["country road"]="鄉間的路",
        ["christmas star (feat. gary yang)"]="聖誕星", ["christmas star"]="聖誕星"
    };

    // Same recording, not a translation. Scope ambiguous English words to the artist
    // and release referenced by the Apple Music editorial/label catalogue.
    // November's Chopin 1721453716; Common Jasmine Orange 1721450027;
    // Greatest Works of Art 1721454339; Still Fantasy 1721454007 / 536285257 (track).
    internal static LyricsRequest Localize(LyricsRequest request)
    {
        var artist = Key(request.Artist);
        var album = Key(request.Album);
        var title = Key(request.Title);
        bool jay = artist is "jay chou" or "周杰倫" or "周杰伦";
        if (jay && (album is "children of the sun" or "太陽之子" or "太阳之子") &&
            JvrChildren.TryGetValue(title,out var jvrTitle))
            return request with {Title=jvrTitle,Artist="周杰倫",Album="太陽之子",RequireChineseOriginal=true};
        if (!jay && artist is not ("jay chou & ashin chen" or "周杰倫 & 五月天阿信" or "周杰伦 & 五月天阿信"))
            return request;

        var localized = (jay, album, title) switch
        {
            (true, "november's chopin" or "11月的蕭邦" or "11月的肖邦", "nocturne") => ("夜曲", "11月的蕭邦"),
            (true, "november's chopin" or "11月的蕭邦" or "11月的肖邦", "hair like snow") => ("髮如雪", "11月的蕭邦"),
            (true, "november's chopin" or "11月的蕭邦" or "11月的肖邦", "maple leaf") => ("楓", "11月的蕭邦"),
            (true, "november's chopin" or "11月的蕭邦" or "11月的肖邦", "romantic cellphone") => ("浪漫手機", "11月的蕭邦"),
            (true, "common jasmine orange" or "七里香", "qi-li-xiang") => ("七里香", "七里香"),
            (true, "still fantasy" or "依然范特西", "chapter seven") => ("夜的第七章", "依然范特西"),
            (_, "greatest works of art" or "最偉大的作品" or "最伟大的作品", "won't cry") => ("說好不哭", "最偉大的作品"),
            (true, "greatest works of art" or "最偉大的作品" or "最伟大的作品", "waiting for you") => ("等你下課", "最偉大的作品"),
            (true, "greatest works of art" or "最偉大的作品" or "最伟大的作品", "greatest works of art") => ("最偉大的作品", "最偉大的作品"),
            _ => ("", "")
        };
        if (localized.Item1.Length == 0) return request;
        var artistName = title switch
        {
            "won't cry" when !jay => "周杰倫 & 五月天阿信",
            _ => "周杰倫"
        };
        return request with { Title = localized.Item1, Artist = artistName, Album = localized.Item2, RequireChineseOriginal = true };
    }

    internal static bool Accepts(LyricsRequest request, LyricsResult result)
    {
        if (!request.RequireChineseOriginal) return true;
        var lyrics = result.Document.Lines.Where(line => !string.IsNullOrWhiteSpace(line.Text)
            && line.Text.Any(char.IsLetter)).ToArray();
        return lyrics.Length > 0 && lyrics.Count(line => LocalizedLyricTypography.HasHan(line.Text) &&
            LocalizedLyricTypography.Detect(line.Text).Length == 0) >= Math.Max(1, (lyrics.Length + 2) / 3);
    }
}
