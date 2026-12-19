using AFMediaBar.Classes.Services.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class HanLyricReadingTests
{
    [TestMethod]
    public void MonolingualHanIsDetectedWithoutChangingJapaneseKoreanOrBilingual()
    {
        Assert.IsTrue(HanLyricReading.IsHanPrimary("\u9ed1\u8272\u7684\u58a8\u67d3\u4e0a\u5b89\u7965"));
        Assert.IsTrue(HanLyricReading.IsHanPrimary("\U00020000\u662f\u4e00\u500b\u6f22\u5b57"));
        Assert.IsFalse(HanLyricReading.IsHanPrimary("\u541b\u304c\u597d\u304d"));
        Assert.IsFalse(HanLyricReading.IsHanPrimary("\u6f22\u5b57 \ud55c\uad6d"));
        Assert.IsFalse(HanLyricReading.IsHanPrimary("English in a \u4e2d\u6587 verse"));
        Assert.IsFalse(HanLyricReading.Use(null,"\u4e2d\u6587",null,null,"English translation",null,null));
        Assert.IsTrue(HanLyricReading.Use(null,"",null,"\u4e2d\u6587",null,null,null));
    }

    [TestMethod]
    public void ChineseSpacingHasHeadroomAndDoesNotStackAllContextAtSongEdges()
    {
        Assert.IsTrue(HanLyricReading.ContextHeight>=HanLyricReading.ContextSize*1.35);
        Assert.IsTrue(HanLyricReading.FarHeight>=HanLyricReading.FarSize*1.35);
        Assert.AreEqual(1,HanLyricReading.MaxExtraRowsPerSide(false));
        Assert.AreEqual(2,HanLyricReading.MaxExtraRowsPerSide(true));
    }
}