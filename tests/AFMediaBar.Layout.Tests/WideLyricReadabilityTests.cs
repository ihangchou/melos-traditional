using System.Windows.Media;
using AFMediaBar.Classes.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class WideLyricReadabilityTests
{
    [STATestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SupportingTextRetainsContrastOnAllSixAlbumSwatches(bool light)
    {
        var baseColor = light ? Color.FromRgb(222,206,214) : Color.FromRgb(35,49,79);
        var field = PanelColorFieldPolicy.BuildFromColor(baseColor, null, light, true);
        var wide = PanelLyricReadability.ResolveWide(field);
        foreach (var surface in new[] {field.FieldStart,field.FieldMid,field.FieldEnd,field.Orb1Core,field.Orb2Core,field.Orb3Core})
        {
            Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(PanelLyricReadability.Composite(wide.Context,surface,.96),surface)>=4.5);
            Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(wide.Translation,surface)>=5);
        }
    }
}