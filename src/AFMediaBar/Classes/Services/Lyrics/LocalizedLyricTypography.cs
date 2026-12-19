using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

/// <summary>Choose language-specific CJK glyphs for original lyrics; translation keeps the selected Traditional Chinese stack.</summary>
internal static class LocalizedLyricTypography
{
    private sealed record Script(string Code);
    private sealed class Families
    {
        public Dictionary<string, FontFamily> Cache { get; } = new();
    }
    private static readonly ConditionalWeakTable<LyricDocument, Script> Documents = new();
    private static readonly ConditionalWeakTable<LyricLine, Script> LineScripts = new();
    internal static void RememberScript(LyricLine line, string script) { if (script.Length > 0) LineScripts.GetValue(line, _ => new Script(script)); }
    internal static void Annotate(LyricDocument doc)
    {
        foreach (var line in doc.Lines) RememberScript(line, ScriptFor(line.Text, doc));
    }
    internal static string LineScript(LyricLine line) => LineScripts.TryGetValue(line, out var script) ? script.Code : Detect(line.Text);
    private static readonly ConditionalWeakTable<FontFamily, Families> FontCache = new();

    internal static string Detect(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (text.Any(c => c is >= '\u3041' and <= '\u30ff' or >= '\uff66' and <= '\uff9f')) return "ja";
        if (text.Any(c => c is >= '\uac00' and <= '\ud7a3' or >= '\u1100' and <= '\u11ff' or >= '\u3131' and <= '\u318e')) return "ko";
        return "";
    }
    internal static bool HasHan(string? text) => text?.Any(c => c is >= '\u3400' and <= '\u9fff') == true;
    internal static string DocumentScript(LyricDocument? doc) => doc is null ? "" :
        Documents.GetValue(doc, d => {
            if (d.PronunciationLanguage == "yue") return new Script("yue");
            var scripts = d.Lines.Select(l => Detect(l.Text)).ToArray();
            int ja = scripts.Count(v => v == "ja"), ko = scripts.Count(v => v == "ko");
            return new Script(ja > ko ? "ja" : ko > ja ? "ko" : "");
        }).Code;
    internal static string ScriptFor(string? text, LyricDocument? doc)
    {
        var own = Detect(text);
        return own.Length != 0 ? own : HasHan(text) ? DocumentScript(doc) : "";
    }
    internal static FontFamily For(FontFamily family, string script)
    {
        if (script != "ja" && script != "ko" || !family.Source.Contains("Noto Sans TC", StringComparison.Ordinal)) return family;
        var cache = FontCache.GetValue(family, _ => new Families()).Cache;
        lock (cache)
        {
            if (cache.TryGetValue(script, out var existing)) return existing;
            var local = script == "ja" ? "Yu Gothic, Yu Gothic UI, Meiryo" : "Malgun Gothic";
            var source = family.Source.Replace("Noto Sans TC, Microsoft JhengHei UI", local + ", Noto Sans TC, Microsoft JhengHei UI", StringComparison.Ordinal);
            return cache[script] = family.BaseUri is null ? new FontFamily(source) : new FontFamily(family.BaseUri, source);
        }
    }
    internal static void Apply(TextBlock block, FontFamily basis, string script)
    {
        block.SetCurrentValue(TextBlock.FontFamilyProperty, For(basis, script));
        block.SetCurrentValue(FrameworkElement.LanguageProperty, XmlLanguage.GetLanguage(script == "ja" ? "ja-JP" : script == "ko" ? "ko-KR" : script == "yue" ? "yue-HK" : "zh-TW"));
    }
}