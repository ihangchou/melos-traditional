using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using AFMediaBar.Classes.Models;
using OpenccFmmsegLib;

namespace AFMediaBar.Classes.Services.Lyrics;

/// <summary>Local, phrase-aware Simplified to Traditional conversion of display translations only.</summary>
internal static class TraditionalLyricTranslation
{
    private sealed record Converted(string Text);
    private static readonly ConditionalWeakTable<LyricLine, Converted> Cache = new();
    private static readonly Regex Han = new(@"[\u3400-\u4DBF\u4E00-\u9FFF]", RegexOptions.Compiled);
    private static readonly Regex QuotedText = new("""(?<![0-9])["＂“]([^"＂“”\r\n]+)["＂”]""", RegexOptions.Compiled);
    private static readonly Regex NonChineseScript = new(@"[\u3040-\u30FF\u31F0-\u31FF\uAC00-\uD7AF\u1100-\u11FF]", RegexOptions.Compiled);
    private static readonly ThreadLocal<OpenccFmmseg> Converter = new(() => new OpenccFmmseg());
    private static int _reportedFailure;

    internal static string Display(LyricLine? line, bool enabled)
    {
        if (line is null || string.IsNullOrEmpty(line.Translation)) return string.Empty;
        if (!enabled) return DisplayChineseQuotes(line.Translation);
        return Cache.GetValue(line, static lyric => new Converted(DisplayChineseQuotes(Convert(lyric.Translation!)))).Text;
    }

    private static string DisplayChineseQuotes(string source)
    {
        if (!Han.IsMatch(source) || NonChineseScript.IsMatch(source) ||
            source.IndexOfAny(['"', '＂', '“', '”']) < 0) return source;
        return QuotedText.Replace(source, "「$1」").Replace('“', '「').Replace('”', '」');
    }

    internal static string Convert(string source)
    {
        if (!Han.IsMatch(source) || NonChineseScript.IsMatch(source)) return source;
        try
        {
            // s2tw = word/phrase disambiguation followed by Taiwan Traditional variants.
            // Do not replace regional vocabulary or punctuation, and never alter source lyrics.
            return Converter.Value!.Convert(source, "s2tw", punctuation: false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or BadImageFormatException or TypeInitializationException)
        {
            if (Interlocked.Exchange(ref _reportedFailure, 1) == 0)
                Trace.TraceWarning("Traditional lyric translation unavailable: {0}", ex.GetType().Name);
            return source;
        }
    }
}