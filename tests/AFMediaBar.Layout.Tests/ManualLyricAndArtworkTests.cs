using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AFMediaBar.Classes.Models;
using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Lyrics;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
namespace AFMediaBar.Layout.Tests;
[TestClass]
public class ManualLyricAndArtworkTests
{
    [TestMethod]
    public void WheelBrowseKeepsIndependentCursorSkipsBlankLinesAndExpires()
    {
        var doc=new LyricDocument([new(0,2,"One"),new(2,4,""),new(4,6,"Two"),new(6,8,"Three")],LyricsSyncType.LineSynced,"test");
        var state=new ManualLyricBrowse();var now=DateTimeOffset.UtcNow;
        Assert.IsTrue(state.Move(doc,1,1,now));Assert.AreEqual("Two",state.Current(doc,now)?.Text);
        Assert.IsTrue(state.Move(doc,1,1,now.AddSeconds(1)));Assert.AreEqual("Three",state.Current(doc,now.AddSeconds(1))?.Text);
        Assert.IsTrue(state.Move(doc,1,-5,now.AddSeconds(2)));Assert.AreEqual("One",state.Current(doc,now.AddSeconds(2))?.Text);
        Assert.IsNull(state.Current(doc,now.AddSeconds(9)));
        Assert.IsTrue(state.Move(doc,1,1,now.AddSeconds(10)));Assert.IsNull(state.Current(doc with {Lines=doc.Lines.ToArray()},now.AddSeconds(10)));
    }
    [TestMethod]
    public void AppleArtworkWaitsForConfirmedMetadataAndNeverKeepsOtherEdition()
    {
        Assert.IsFalse(MediaSnapshotBuilder.AppleArtworkMetadataReady("Connecting.","",0));
        Assert.IsFalse(MediaSnapshotBuilder.AppleArtworkMetadataReady("Song","Artist",0));
        Assert.IsTrue(MediaSnapshotBuilder.AppleArtworkMetadataReady("Song","Artist",211));
        Assert.IsTrue(MediaSnapshotBuilder.AppleArtworkEditionChanged("Original Album","Deluxe Edition"));
        Assert.IsFalse(MediaSnapshotBuilder.AppleArtworkEditionChanged("Original Album",""));
        Assert.IsFalse(MediaSnapshotBuilder.AppleArtworkEditionChanged("Original Album","original album"));
    }    [STATestMethod]
    public void EdgeContinuationCanBeGeneratedWithoutLengthyPixelLoops()
    {
        const int n=96;var pixels=new byte[n*n*4];
        for(int i=0;i<pixels.Length;i+=4){pixels[i]=80;pixels[i+1]=120;pixels[i+2]=200;pixels[i+3]=255;}
        var image=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);
        _=ArtworkEdgeContinuation.Create(image);
        var sw=Stopwatch.StartNew();for(int i=0;i<5;i++)_=ArtworkEdgeContinuation.Create(image);sw.Stop();
        Console.WriteLine($"Mean continuity: {sw.Elapsed.TotalMilliseconds/5:F2} ms");
        Assert.IsTrue(sw.ElapsedMilliseconds<1000);
    }
}