using System.Windows.Media;
using AFMediaBar.Classes.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass] public class PanelLyricReadabilityTests
{
    [TestMethod]
    public void NativeHierarchyKeepsWordsAndTranslationLegible()
    {
        foreach(var light in new[]{true,false})
        {
            var bg=light?Color.FromRgb(245,224,221):Color.FromRgb(39,30,51);
            var bad=light?Colors.White:Colors.Black;
            var field=PanelColorFieldPolicy.Resolve(null,bg) with {IsLightSurface=light,FieldStart=bg,FieldMid=bg,FieldEnd=bg,Orb1Core=bg,Orb2Core=bg,Orb3Core=bg,LyricSung=bad,LyricUnsung=bad,LyricPeak=bad,LyricContext=bad};
            var ink=PanelLyricReadability.Resolve(field);
            Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(ink.Sung,bg)>=6.6);
            Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(PanelLyricReadability.Composite(ink.Unsung,bg),bg)>=4.8);
            Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(PanelLyricReadability.Composite(ink.Translation,bg),bg)>=5);
            Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(PanelLyricReadability.Composite(ink.Context,bg,.79),bg)>=4.1);
        }
                Assert.IsTrue(PanelLyricReadability.ContextOpacity(41)>PanelLyricReadability.ContextOpacity(64));
        var red=Color.FromRgb(160,35,43);
        var dark=PanelColorFieldPolicy.Resolve(null,red) with {IsLightSurface=false,FieldMid=red,FieldEnd=red,FieldStart=red};
        var subdued=PanelLyricReadability.CalmAlbumGround(dark);
        Assert.IsTrue(subdued.FieldMid.R<red.R && subdued.FieldMid.R>subdued.FieldMid.G*2);
        Assert.AreEqual(dark with {IsLightSurface=true},PanelLyricReadability.CalmAlbumGround(dark with {IsLightSurface=true}));
    }
}