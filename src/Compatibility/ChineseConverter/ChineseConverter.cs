using System;
using OpenccFmmsegLib;

namespace Microsoft.International.Converters.TraditionalChineseToSimplifiedConverter;

// Compatibility surface required by Lyricify.Lyrics.Helper 0.2.1. The
// implementation and dictionaries are provided by OpenCC, not Microsoft.
public enum ChineseConversionDirection
{
    SimplifiedToTraditional = 0,
    TraditionalToSimplified = 1,
}

public static class ChineseConverter
{
    public static string Convert(string? text, ChineseConversionDirection direction)
    {
        var config = direction switch
        {
            ChineseConversionDirection.SimplifiedToTraditional => "s2t",
            ChineseConversionDirection.TraditionalToSimplified => "t2s",
            _ => throw new ArgumentOutOfRangeException(nameof(direction)),
        };
        if (string.IsNullOrEmpty(text)) return string.Empty;
        using var converter = new OpenccFmmseg();
        return converter.Convert(text, config, punctuation: false);
    }
}
