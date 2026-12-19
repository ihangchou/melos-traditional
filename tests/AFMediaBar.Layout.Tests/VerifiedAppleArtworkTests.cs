using System.Text.Json;
using AFMediaBar.Classes.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public class VerifiedAppleArtworkTests
{
    [TestMethod]
    public void ExactAlbumKeyDoesNotAliasDifferentEdition()
    {
        Assert.AreEqual(VerifiedAppleArtworkCache.Key("Taylor Swift","Lover"),VerifiedAppleArtworkCache.Key("taylor swift","lover"));
        Assert.AreNotEqual(VerifiedAppleArtworkCache.Key("Taylor Swift","Lover"),VerifiedAppleArtworkCache.Key("Taylor Swift","Lover (Remix) - Single"));
        Assert.AreEqual("Lover", MediaSnapshotBuilder.ResolveEffectiveAlbumTitle(AppleMusicTimeline.SourceId,null,null,"Taylor Swift - Lover"));
        Assert.AreEqual("After LIKE - Single",MediaSnapshotBuilder.ResolveEffectiveAlbumTitle(AppleMusicTimeline.SourceId,null,null,"IVE - After LIKE - Single"));
    }
    [TestMethod]
    public void RejectsFuzzyAlbumAndAmbiguousExactAlbum()
    {
        using var d=JsonDocument.Parse("""[{"collectionName":"Lover (Remix) - Single","artistName":"Taylor Swift","artworkUrl100":"https://is1-ssl.mzstatic.com/remix/100x100bb.jpg"},{"collectionName":"Lover","artistName":"Other Artist","artworkUrl100":"https://is1-ssl.mzstatic.com/other/100x100bb.jpg"},{"collectionName":"Lover","artistName":"Taylor Swift","artworkUrl100":"https://is1-ssl.mzstatic.com/original/100x100bb.jpg"}]""");
        Assert.AreEqual("https://is1-ssl.mzstatic.com/original/512x512bb.jpg",VerifiedAppleArtworkCache.SelectExactAlbum(d.RootElement,"Taylor Swift","Lover"));
        Assert.IsNull(VerifiedAppleArtworkCache.SelectExactAlbum(d.RootElement,"Taylor Swift","Lover Deluxe"));
    }

    [TestMethod]
    public void RequestsLargerPixelsOnSameExactArtworkAndNeverDowngrades()
    {
        const string source="https://is1-ssl.mzstatic.com/image/thumb/100x100bb.jpg";
        Assert.AreEqual("https://is1-ssl.mzstatic.com/image/thumb/1024x1024bb.jpg",
            VerifiedAppleArtworkCache.ResizeCatalogUrl(source,1024));
        Assert.AreEqual("https://is1-ssl.mzstatic.com/100x100bb/art/768x768bb.jpg",
            VerifiedAppleArtworkCache.ResizeCatalogUrl("https://is1-ssl.mzstatic.com/100x100bb/art/512x512bb.jpg",768));
        Assert.IsNull(VerifiedAppleArtworkCache.ResizeCatalogUrl("https://other.example/image/100x100bb.jpg",1024));
        Assert.IsTrue(VerifiedAppleArtworkCache.IsResolutionUpgrade(256,768));
        Assert.IsTrue(VerifiedAppleArtworkCache.IsResolutionUpgrade(768,1024));
        Assert.IsFalse(VerifiedAppleArtworkCache.IsResolutionUpgrade(768,512));
        Assert.IsFalse(VerifiedAppleArtworkCache.IsResolutionUpgrade(768,780));
    }
}