using AFMediaBar.Classes.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Windows.Media;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class DesktopJacketPaletteTests
{
    [STATestMethod]
    public void LoverLikePaperUsesLightAlbumTintAndReadableDarkText()
    {
        var field = PanelColorFieldPolicy.BuildFromColor(Color.FromRgb(218, 196, 205), null, true, true)
            with { IsLightSurface = true, FieldStart = Color.FromRgb(228,214,220), FieldEnd = Color.FromRgb(219,205,212) };
        var jacket = DesktopJacketPalette.Resolve(field);
        foreach (var edge in new[] {jacket.Header, jacket.Caption})
        {
            Assert.IsTrue(edge.Tint.R > 225 && edge.Tint.B > 225);
            Assert.IsTrue(edge.Ink.R < 120 && edge.Ink.B < 130);
            VerifyContrast(edge, Colors.Black);
        }
    }
    [STATestMethod]
    public void DarkAlbumRetainsTintAndReadableLightText()
    {
        var field = PanelColorFieldPolicy.BuildFromColor(Color.FromRgb(37,64,120), null, false, true)
            with { IsLightSurface = false, FieldStart=Color.FromRgb(30,47,68), FieldEnd=Color.FromRgb(18,29,51) };
        var jacket = DesktopJacketPalette.Resolve(field);
        foreach (var edge in new[] {jacket.Header, jacket.Caption})
        {
            Assert.IsTrue(edge.Tint.B > edge.Tint.R);
            Assert.IsTrue(edge.Ink.R > 170);
            VerifyContrast(edge, Colors.White);
        }
    }
    private static void VerifyContrast(DesktopJacketPalette.Edge edge, Color cover)
    {
        var bg = PanelLyricReadability.Composite(Color.FromArgb(edge.Alpha,edge.Tint.R,edge.Tint.G,edge.Tint.B), cover);
        var fg = PanelLyricReadability.Composite(edge.Ink, bg, .88);
        Assert.IsTrue(PanelArtworkPalettePolicy.ContrastRatio(fg,bg) >= 4.5);
    }
}