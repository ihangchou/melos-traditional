using System.Runtime.CompilerServices;
using System.Globalization;
using System.Text;
using System.Text.Json;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

internal static class LyricOriginalOrthography
{
    private static readonly ConditionalWeakTable<LyricLine, LyricLine> Traditional = new();
    private static readonly ConditionalWeakTable<LyricLine, LyricLine> Japanese = new();
    private sealed record Rules(Dictionary<string, string> Characters, Dictionary<char, KeyValuePair<string, string>[]> Phrases);
    // Mapping data: kyujitai.js 1.3.0 by Koki Takahashi (MIT).
    // https://github.com/hakatashi/kyujitai.js
    // Prefer BMP JIS old glyphs; otherwise use the dictionary's Japanese variation
    // selector. Word timing is attached to grapheme boundaries, not UTF-16 positions.
    private static readonly Lazy<Rules> OldJapanese = new(ReadRules);

    internal static LyricLine Display(LyricLine source, bool chineseTraditional, LyricDocument? document = null)
    {
        var script = LocalizedLyricTypography.LineScript(source);
        if (script.Length == 0 && document is not null)
            script = LocalizedLyricTypography.ScriptFor(source.Text, document);
        if (script == "ja")
            return Japanese.GetValue(source, static lyric => Reframe(lyric, ToOldJapanese(lyric.Text)));
        if (script == "ko" || !chineseTraditional || !LocalizedLyricTypography.HasHan(source.Text))
            return source;
        var display = Traditional.GetValue(source, static lyric => Reframe(lyric, TraditionalLyricTranslation.Convert(lyric.Text)));
        LocalizedLyricTypography.RememberScript(display, script);
        return display;
    }

    private static LyricLine Reframe(LyricLine source, string converted)
    {
        if (source.Text == converted) return source;
        // Re-map the complete phrase, not one character at a time: a word boundary
        // used for timing is not necessarily a word boundary for OpenCC.
        var words = new List<LyricWord>(source.Words.Count);
        int cursor = 0;
        var oldEdges = StringInfo.ParseCombiningCharacters(source.Text).Append(source.Text.Length).ToArray();
        var newEdges = StringInfo.ParseCombiningCharacters(converted).Append(converted.Length).ToArray();
        if (oldEdges.Length == newEdges.Length)
        {
            foreach (var word in source.Words)
            {
                int at = source.Text.IndexOf(word.Text, cursor, StringComparison.Ordinal);
                if (at < 0) { words.Clear(); break; }
                int first = Array.BinarySearch(oldEdges, at);
                int last = Array.BinarySearch(oldEdges, at + word.Text.Length);
                if (first < 0 || last < 0) { words.Clear(); break; }
                words.Add(word with { Text = converted[newEdges[first]..newEdges[last]] });
                cursor = at + word.Text.Length;
            }
        }
        return new LyricLine(source.Start, source.End, converted)
        {
            Words = words, Translation = source.Translation, Romanization = source.Romanization,
            HasExplicitEnd = source.HasExplicitEnd, IsBackground = source.IsBackground
        };
    }

    internal static string ToOldJapanese(string value)
    {
        if (value.Length == 0) return value;
        var rules = OldJapanese.Value;
        var output = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length;)
        {
            if (rules.Phrases.TryGetValue(value[i], out var phrases))
            {
                var phrase = phrases.FirstOrDefault(p => value.AsSpan(i).StartsWith(p.Key, StringComparison.Ordinal));
                if (phrase.Key is not null)
                {
                    output.Append(phrase.Value);
                    i += phrase.Key.Length;
                    continue;
                }
            }
            int width = char.IsSurrogatePair(value, i) ? 2 : 1;
            string character = value.Substring(i, width);
            // Treat a base and its existing variation selector as one glyph; replacing
            // the base must not leave two competing selectors attached to it.
            if (i + width < value.Length && Rune.TryGetRuneAt(value, i + width, out var next) &&
                (next.Value is >= 0xE0100 and <= 0xE01EF or >= 0xFE00 and <= 0xFE0F))
                width += next.Utf16SequenceLength;
            output.Append(ReplaceJapaneseChar(character, rules.Characters));
            i += width;
        }
        return output.ToString();
    }

    private static string ReplaceJapaneseChar(string character, Dictionary<string, string> characters) =>
        characters.TryGetValue(character, out var old) ? old : character;

    private static Rules ReadRules()
    {
        using var source = typeof(LyricOriginalOrthography).Assembly.GetManifestResourceStream("AFMediaBar.KyujitaiData")
            ?? throw new InvalidOperationException("Missing Japanese lyric character table.");
        using var json = JsonDocument.Parse(source);
        var data = json.RootElement;
        var characters = new Dictionary<string, string>(StringComparer.Ordinal);
        var jisCompatibility = new Dictionary<string,string>(StringComparer.Ordinal);
        for (int code = 0xFA30; code <= 0xFA6D; code++)
        {
            string glyph = ((char)code).ToString();
            string normalized = glyph.Normalize(NormalizationForm.FormKC);
            if (normalized.Length == 1 && normalized != glyph) jisCompatibility.TryAdd(normalized, glyph);
        }
        foreach (var row in data.GetProperty("kyuji").EnumerateArray())
        {
            string modern = row[0].GetString()!, old = row[1].GetString()!;
            if (modern != old && modern.Length <= 2 && old.Length <= 2) characters[modern] = old;
            else if (modern == old && row.GetArrayLength() > 2 && row[2].ValueKind == JsonValueKind.String)
            {
                if (jisCompatibility.TryGetValue(modern, out var glyph))
                    characters[modern] = glyph;
                else if (int.TryParse(row[2].GetString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var selector) &&
                         selector is >= 0xE0100 and <= 0xE01EF)
                    characters[modern] = old + char.ConvertFromUtf32(selector);
            }
        }
        var phrases = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var rule in data.GetProperty("douon").EnumerateArray())
        {
            var modern = rule.GetProperty("new").EnumerateArray().Select(x => x.GetString()!).ToArray();
            string old = rule.GetProperty("old")[0].GetString()!;
            foreach (var word in rule.GetProperty("words").EnumerateArray().Select(x => x.GetString()!))
            foreach (string spelling in modern)
            {
                string key = word.Replace(modern[0], spelling, StringComparison.Ordinal);
                string mapped = phrases.GetValueOrDefault(key, key).Replace(spelling, old, StringComparison.Ordinal);
                phrases[key] = mapped;
            }
        }
        foreach (var key in phrases.Keys.ToArray())
        {
            var mapped = new StringBuilder();
            foreach (var c in phrases[key].EnumerateRunes())
                mapped.Append(ReplaceJapaneseChar(c.ToString(), characters));
            phrases[key] = mapped.ToString();
        }
        foreach (var excluded in data.GetProperty("exclude").EnumerateArray().Select(x => x.GetString()!))
            phrases[excluded] = excluded;
        return new Rules(characters, phrases.Where(x => x.Key.Length != 0).GroupBy(x => x.Key[0])
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Key.Length).ToArray()));
    }
}