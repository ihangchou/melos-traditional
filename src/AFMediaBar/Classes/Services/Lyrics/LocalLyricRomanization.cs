using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Classes.Services.Lyrics;

internal static class LocalLyricRomanization
{
    private static LyricLine WithReading(LyricLine line,string? reading) =>
        new(line.Start,line.End,line.Text)
        {
            HasExplicitEnd=line.HasExplicitEnd, Words=line.Words, Translation=line.Translation,
            Romanization=reading, IsBackground=line.IsBackground
        };

    internal static string Combined(LyricLine line, string translation, bool multiline = false)
    {
        var original = line.Text?.Trim() ?? "";
        var roman = line.Romanization?.Trim() ?? "";
        if (roman == original) roman = "";
        if (translation == original) translation = "";
        if (translation == roman) roman = "";
        if (LocalizedLyricTypography.LineScript(line).Length > 0 && !string.IsNullOrWhiteSpace(roman) && !string.IsNullOrWhiteSpace(translation))
            return roman + (multiline ? "\n" : "  \u00b7  ") + translation;
        return !string.IsNullOrWhiteSpace(translation) ? translation : roman;
    }

    internal static async Task<LyricsResult> EnrichAsync(LyricsResult result, CancellationToken token)
    {
        var doc = result.Document;
        if (doc.PronunciationLanguage == "yue")
        {
            // A source may provide Mandarin pinyin for Han lyrics regardless of
            // the recording. For confirmed Cantonese use the local Jyutping lexicon,
            // never show an unverified reading as if it were sung.
            var checkedLines = doc.Lines.Select(line =>
                LocalizedLyricTypography.HasHan(line.Text) &&
                LocalizedLyricTypography.Detect(line.Text).Length == 0 &&
                !string.IsNullOrEmpty(line.Romanization) ? WithReading(line, null) : line).ToArray();
            result = result with { Document = doc = doc with { Lines = checkedLines } };
        }
        LocalizedLyricTypography.Annotate(doc);
        var wanted = doc.Lines.Select((line, index) => new {
            line, index, lang = LocalizedLyricTypography.ScriptFor(line.Text, doc)
        }).Where(x => x.lang.Length > 0 && string.IsNullOrWhiteSpace(x.line.Romanization)).ToArray();
        if (wanted.Length == 0) return result;
        var python = Path.Combine(AppContext.BaseDirectory, "Assets", "Romanization", "Python", "python.exe");
        if (!File.Exists(python)) python = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Python", "Python312", "python.exe");
        var script = Path.Combine(AppContext.BaseDirectory, "Assets", "Romanization", "romanize.py");
        if (!File.Exists(python) || !File.Exists(script)) return result;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        using var process = new Process { StartInfo = new ProcessStartInfo {
            FileName = python, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        }};
        process.StartInfo.ArgumentList.Add("-I");
        process.StartInfo.ArgumentList.Add("-B");
        process.StartInfo.ArgumentList.Add(script);
        try
        {
            if (!process.Start()) return result;
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.StandardInput.WriteAsync(JsonSerializer.Serialize(wanted.Select(x => new { x.lang, text = x.line.Text })).AsMemory(), timeout.Token).ConfigureAwait(false);
            process.StandardInput.Close();
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            var values = JsonSerializer.Deserialize<string[]>(await output.ConfigureAwait(false));
            _ = await error.ConfigureAwait(false);
            if (process.ExitCode != 0 || values is null || values.Length != wanted.Length) return result;
            var lines = doc.Lines.ToArray();
            int generated = 0;
            for (int i = 0; i < values.Length; i++)
            {
                string? value = values[i]?.Trim();
                var line = wanted[i].line;
                if (string.IsNullOrWhiteSpace(value) || value == line.Text) continue;
                lines[wanted[i].index] = WithReading(line, value);
                LocalizedLyricTypography.RememberScript(lines[wanted[i].index], wanted[i].lang);
                generated++;
            }
            if (generated == 0) return result;
            AppLogService.Current?.Info("Lyrics", $"Local dictionary romanization: {generated} lines generated; source readings retained.");
            return result with { Document = doc with { Lines = lines } };
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception) { return result; }
        finally { try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { } }
    }
}