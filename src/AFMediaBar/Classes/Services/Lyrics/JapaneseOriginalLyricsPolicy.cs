using AFMediaBar.Classes.Models;
namespace AFMediaBar.Classes.Services.Lyrics;

/// <summary>
/// Apple Music localizes Japanese song titles in English storefronts. A lyrics entry
/// may have identical title/artist/album/duration but be a Latin reading or an English
/// recording. Known original-release metadata takes precedence over that entry.
/// </summary>
internal static class JapaneseOriginalLyricsPolicy
{
    private static bool Eq(string? a,string b)=>string.Equals(a?.Trim(),b,StringComparison.OrdinalIgnoreCase);
    private static bool ExplicitEnglish(string? text)=>text?.Contains("English Version",StringComparison.OrdinalIgnoreCase)==true
        || text?.StartsWith("E-SIDE",StringComparison.OrdinalIgnoreCase)==true;
    internal static LyricsRequest Localize(LyricsRequest request)
    {
        if (Eq(request.Artist,"Aimer") && (Eq(request.Title,"Zankyosanka") || Eq(request.Title,"\u6b8b\u97ff\u6563\u6b4c")) &&
            (Eq(request.Album,"Zankyosanka / Asa ga kuru - EP") || Eq(request.Album,"\u6b8b\u97ff\u6563\u6b4c / \u671d\u304c\u6765\u308b - EP")))
            return request with { Title = "\u6b8b\u97ff\u6563\u6b4c", Album = "\u6b8b\u97ff\u6563\u6b4c / \u671d\u304c\u6765\u308b - EP", RequireJapaneseOriginal = true };
        if(!Eq(request.Artist,"YOASOBI")||ExplicitEnglish(request.Title)||ExplicitEnglish(request.Album))
            return request;
        string title=request.Title.Trim(),album=request.Album.Trim();
        bool idol=Eq(title,"Idol")||Eq(title,"アイドル");
        bool monster=Eq(title,"Monster")||Eq(title,"怪物");
        bool idolRelease=Eq(album,"THE BOOK 3")||Eq(album,"Idol - Single")||Eq(album,"アイドル - Single")||Eq(album,"Idol")||Eq(album,"アイドル");
        bool monsterRelease=Eq(album,"THE BOOK 2")||Eq(album,"Monster - Single")||Eq(album,"怪物 - Single")||Eq(album,"Monster")||Eq(album,"怪物");
        if(idol&&idolRelease)
            return request with {Title="アイドル",Album=Eq(album,"THE BOOK 3")?album:"アイドル - Single",RequireJapaneseOriginal=true};
        if(monster&&monsterRelease)
            return request with {Title="怪物",Album=Eq(album,"THE BOOK 2")?album:"怪物 - Single",RequireJapaneseOriginal=true};
        // On explicitly Japanese-titled songs from validated original-album series,
        // distinguish native Japanese text from a romanized upload without touching English releases.
        if((Eq(album,"THE BOOK")||Eq(album,"THE BOOK 2")||Eq(album,"THE BOOK 3")||Eq(album,"THE BOOK for,"))&&
            LocalizedLyricTypography.Detect(title)=="ja")
            return request with {RequireJapaneseOriginal=true};
        return request;
    }
    internal static bool HasJapaneseLines(IEnumerable<string?> lines)
    {
        var usable=lines.Where(line=>!string.IsNullOrWhiteSpace(line) &&
            line!.Any(c=>char.IsLetter(c))).ToArray();
        if(usable.Length==0)return false;
        int kana=usable.Count(line=>LocalizedLyricTypography.Detect(line)=="ja");
        // Deliberately allow English interjections, but reject wholly Latin transliterations
        // and English versions. Japanese kanji-only lines do not count against the original.
        int japan=usable.Count(line=>LocalizedLyricTypography.Detect(line)=="ja"||LocalizedLyricTypography.HasHan(line));
        return kana>=Math.Min(2,usable.Length)&&japan>=Math.Ceiling(usable.Length*.45);
    }
    internal static bool Accepts(LyricsRequest request,LyricsResult result)=>
        !request.RequireJapaneseOriginal||HasJapaneseLines(result.Document.Lines.Select(line=>line.Text));
}