using System.Text;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

/// <summary>One spacing and focus policy for monolingual Han lyrics, independent of card size.</summary>
internal static class HanLyricReading
{
    internal const double MainSize=22.5, ContextSize=15.5, ContextHeight=22, FarSize=14.5, FarHeight=21, Gap=10;

    internal static bool IsHanPrimary(string? text)
    {
        if(string.IsNullOrWhiteSpace(text) || LocalizedLyricTypography.Detect(text).Length>0)return false;
        int han=0, others=0;
        foreach(var rune in text.EnumerateRunes())
        {
            int code=rune.Value;
            if(code is >=0x3400 and <=0x9fff or >=0xf900 and <=0xfaff or >=0x20000 and <=0x323af)han++;
            else if(Rune.IsLetter(rune))others++;
        }
        return han>0 && 5*others<=han;
    }

    internal static bool Use(LyricDocument? document,string? active,string? previous,string? next,
        string? activeSub,string? previousSub,string? nextSub)
    {
        if(LocalizedLyricTypography.DocumentScript(document).Length>0 ||
            !string.IsNullOrWhiteSpace(activeSub) || !string.IsNullOrWhiteSpace(previousSub) ||
            !string.IsNullOrWhiteSpace(nextSub))return false;
        string? focal=!string.IsNullOrWhiteSpace(active) ? active : next ?? previous;
        return IsHanPrimary(focal);
    }

    internal static int MaxExtraRowsPerSide(bool hasOtherSide) => hasOtherSide ? 2 : 1;
}