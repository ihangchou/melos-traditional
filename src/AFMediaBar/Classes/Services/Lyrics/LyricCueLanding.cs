using AFMediaBar.Classes.Models;
namespace AFMediaBar.Classes.Services.Lyrics;

internal static class LyricCueLanding
{
    // The Apple Music Windows scrubber reports whole seconds and can truncate
    // 6.97 to 6, which is still in the prelude. Only advance to the next whole
    // second when it remains inside the requested sung line.
    internal static double Resolve(string? source, LyricLine line, double duration)
    {
        if (!NativeMediaTransport.IsAppleMusic(source)) return line.Start;
        double nextSecond = Math.Ceiling(line.Start);
        return nextSecond < Math.Min(line.End, duration) ? nextSecond : line.Start;
    }
}