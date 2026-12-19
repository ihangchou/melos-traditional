using System.IO;
using AFMediaBar.Classes.Models;

namespace AFMediaBar.Views.Windows;

internal static class AppleMotionCoverPilot
{
    internal static string? ResolveKey(string? artist, string? album) =>
        !IsAlbumArtist(artist, album) ? null :
        string.Equals(album?.Trim(), "Lover", StringComparison.OrdinalIgnoreCase) ? "lover" :
        string.Equals(album?.Trim(), "The Life of a Showgirl", StringComparison.OrdinalIgnoreCase) ? "showgirl" : null;

    private static bool IsAlbumArtist(string? artist, string? album)
    {
        var value = artist?.Trim();
        if (string.Equals(value, "Taylor Swift", StringComparison.OrdinalIgnoreCase)) return true;
        return !string.IsNullOrWhiteSpace(album) &&
            (string.Equals(value, "Taylor Swift - " + album.Trim(), StringComparison.OrdinalIgnoreCase) ||
             string.Equals(value, "Taylor Swift – " + album.Trim(), StringComparison.OrdinalIgnoreCase) ||
             string.Equals(value, "Taylor Swift — " + album.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    internal static string? ResolveLocalFile(string key) =>
        AppleMotionCatalog.ResolveCachedFile(AppleMotionCatalog.CacheFolder,key);
}