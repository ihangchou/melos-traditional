using System.IO;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenccFmmsegLib;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services.Lyrics;
namespace AFMediaBar;
internal static class PackageSmokeCheck
{
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static int Run()
    {
        try
        {
            string root = AppContext.BaseDirectory;
            var input = "\u7687\u540e\u540e\u6765\u7406\u53d1";
            var expected = "\u7687\u540e\u5f8c\u4f86\u7406\u9aee";
            using var converter = new OpenccFmmseg();
            if (converter.Convert(input, "s2tw", punctuation: false) != expected) return 11;
            if (Lyricify.Lyrics.Helpers.General.ChineseHelper.ToTC("\u6c49\u5b57", force: true) != "\u6f22\u5b57" ||
                Lyricify.Lyrics.Helpers.General.ChineseHelper.ToSC("\u6f22\u5b57", force: true) != "\u6c49\u5b57") return 18;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 16, 16));
            var bitmap = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var pixels = new byte[16*16*4]; bitmap.CopyPixels(pixels, 64, 0);
            if (pixels[3] != 255) return 12;
            if (!File.Exists(Path.Combine(root,"Assets","Focus","viewer.js")) ||
                !File.Exists(Path.Combine(root,"Assets","Focus","stage.css")) ||
                !File.Exists(Path.Combine(root,"MelosAppleMusicFollower.exe"))) return 13;
            string py = Path.Combine(root,"Assets","Romanization","Python","python.exe");
            // The compact installer can use the same local Python fallback as the lyric runtime.
            if (!File.Exists(py)) py = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "Python", "Python312", "python.exe");
            string script = Path.Combine(root,"Assets","Romanization","romanize.py");
            if (!File.Exists(py) || !File.Exists(script)) return 14;
            var lyric = new LyricDocument([new LyricLine(1, 2, "\u4f60\u597d")], LyricsSyncType.LineSynced, "self-test");
            var track = new LyricsRequest("\u591c\u6a5f", "Priscilla Chan", "\u6c38\u9060\u662f\u4f60\u7684\u670b\u53cb", 240, null);
            var marked = CantoneseLyricsPolicy.Mark(lyric, track);
            if (marked.PronunciationLanguage != "yue") return 19;
            if (CantoneseLyricsPolicy.Mark(lyric, track with { AppleCatalogTrackId = 667921994 }).PronunciationLanguage == "yue")
                return 20;
            using var proc = new Process { StartInfo = new ProcessStartInfo(py) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8
            }};
            proc.StartInfo.ArgumentList.Add("-I");proc.StartInfo.ArgumentList.Add("-B");proc.StartInfo.ArgumentList.Add(script);
            if (!proc.Start()) return 15;
            proc.StandardInput.Write(JsonSerializer.Serialize(new[] {
                new { lang = "ja", text = "\u541b\u306f\u592a\u967d" },
                new { lang = "ko", text = "\uc0ac\ub791\ud574" },
                new { lang = marked.PronunciationLanguage, text = marked.Lines[0].Text }
            }));
            proc.StandardInput.Close();
            var output = proc.StandardOutput.ReadToEndAsync();
            var err = proc.StandardError.ReadToEndAsync();
            if (!proc.WaitForExit(20000)) { proc.Kill(true); return 16; }
            var result = JsonSerializer.Deserialize<string[]>(output.GetAwaiter().GetResult());
            _ = err.GetAwaiter().GetResult();
            if (proc.ExitCode != 0 || result is null || result.Length != 3 ||
                !result[0].StartsWith("kimi wa tai", StringComparison.Ordinal) || result[1] != "saranghae" || result[2] != "nei5 hou2") return 17;
            return 0;
        }
        catch { return 99; }
    }
}
