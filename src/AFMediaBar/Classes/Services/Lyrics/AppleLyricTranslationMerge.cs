using System.Text.RegularExpressions;
using System.Text;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

internal static class AppleLyricTranslationMerge
{
    private static readonly Regex Han = new(@"[\u3400-\u4DBF\u4E00-\u9FFF]", RegexOptions.Compiled);
    private static readonly Regex EastAsian = new(@"[\u3040-\u30FF\u3400-\u9FFF\uAC00-\uD7AF]", RegexOptions.Compiled);
    private static readonly Regex Latin = new(@"[A-Za-z]", RegexOptions.Compiled);
    private static readonly Regex NonWord = new(@"[^\p{L}\p{N}]", RegexOptions.Compiled);
    private static readonly Regex KanaOrHangul = new(@"[\u3041-\u3096\u30A1-\u30FA\u31F0-\u31FF\u1100-\u11FF\u3131-\u318E\uAC00-\uD7A3\uFF66-\uFF9D]",RegexOptions.Compiled);
    private static bool Chinese(string? text) => !string.IsNullOrWhiteSpace(text) && Han.IsMatch(text) && !KanaOrHangul.IsMatch(text);
    private static bool HasChinese(LyricLine line) => Chinese(line.Translation) &&
        Normalize(line.Translation!) != Normalize(line.Text);
    private static string Normalize(string text) => NonWord.Replace(text.Normalize(NormalizationForm.FormKC), "").ToLowerInvariant();
    internal static int CountChinese(LyricDocument doc) => doc.Lines.Count(HasChinese);

    internal static bool NeedsChinese(LyricDocument doc)
    {
        if (doc.SyncType is LyricsSyncType.Unsynced or LyricsSyncType.Unknown || doc.Lines.Count < 4) return false;
        var vocal = doc.Lines.Where(x => !x.IsBackground && !string.IsNullOrWhiteSpace(x.Text)).ToArray();
        if (vocal.Length < 4) return false;
        bool japaneseOrKorean = LocalizedLyricTypography.DocumentScript(doc) is "ja" or "ko";
        bool latin = vocal.Count(x => Latin.IsMatch(x.Text) && !EastAsian.IsMatch(x.Text)) >= 0.85 * vocal.Length;
        return (japaneseOrKorean || latin) && CountChinese(doc) < 0.85 * vocal.Length;
    }

    internal static LyricDocument AddMissing(LyricDocument primary, LyricDocument alternate)
    {
        if (!NeedsChinese(primary) || CountChinese(alternate) == 0 ||
            alternate.SyncType is LyricsSyncType.Unsynced or LyricsSyncType.Unknown) return primary;
        var index = alternate.Lines.Where(x => !x.IsBackground)
            .Select(x => (Key: Normalize(x.Text), Line: x)).Where(x => x.Key.Length >= 3)
            .ToLookup(x => x.Key, x => x.Line, StringComparer.Ordinal);
        var aligned = new Dictionary<int, LyricLine>();
        var anchored = new List<(int I, double Time)>();
        int eligible = 0;
        for (int i = 0; i < primary.Lines.Count; i++)
        {
            var line = primary.Lines[i];
            var key = Normalize(line.Text);
            if (key.Length < 3 || line.IsBackground) continue;
            eligible++;
            var options = index[key].Where(x => Math.Abs(x.Start - line.Start) <= 2.5).Take(2).ToArray();
            if (options.Length != 1 || anchored.Count > 0 && options[0].Start <= anchored[^1].Time) continue;
            anchored.Add((i, options[0].Start));
            if (HasChinese(options[0])) aligned[i] = options[0];
        }
        if (anchored.Count < Math.Max(4, Math.Ceiling(eligible * 0.55)) ||
            anchored.Select(x => Normalize(primary.Lines[x.I].Text)).Distinct().Count() < 3 ||
            primary.Lines[anchored[^1].I].Start - primary.Lines[anchored[0].I].Start <
                0.65 * (primary.Lines[^1].Start - primary.Lines[0].Start)) return primary;

        var lines = primary.Lines.ToArray();
        bool changed = false;
        foreach (var (i, other) in aligned)
        {
            var line = lines[i];
            if (HasChinese(line)) continue;
            lines[i] = new LyricLine(line.Start, line.End, line.Text)
            {
                HasExplicitEnd = line.HasExplicitEnd, Words = line.Words, IsBackground = line.IsBackground,
                Romanization = line.Romanization, Translation = other.Translation
            };
            changed = true;
        }
        return changed ? primary with { Lines = lines } : primary;
    }
}