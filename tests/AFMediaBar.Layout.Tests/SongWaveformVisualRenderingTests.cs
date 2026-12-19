using AFMediaBar.Classes.Services;
using AFMediaBar.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class SongWaveformVisualRenderingTests
{
    private static (int NearBaseline,int AwayFromBaseline,int LeftOfCentre,int RightOfCentre) Ink(float[] samples)
    {
        const int width=320,height=120;
        var element=new PanelMelodyStage();
        element.SetHighContrastMode(true);
        element.SetSongWaveform(samples);
        element.Measure(new Size(width,height));
        element.Arrange(new Rect(0,0,width,height));
        element.UpdateLayout();
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(element);
        var pixels=new byte[width*height*4];
        bitmap.CopyPixels(pixels,width*4,0);
        int near=0,away=0,left=0,right=0;
        int baseline=(int)(height*PanelMelodyStage.FullCenterYFraction);
        for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                if(pixels[(y*width+x)*4+3]==0)continue;
                if(Math.Abs(y-baseline)<3){near++;continue;}
                away++;
                if(x<width/2)left++;else right++;
            }
        return (near,away,left,right);
    }

    [STATestMethod]
    public void MissingOrSilentInputDoesNotInventAnAnimation()
    {
        var absent=Ink([]);
        var silent=Ink(new float[SongWaveformCapture.ValueCount]);
        Assert.IsTrue(absent.NearBaseline>0);
        Assert.AreEqual(0,absent.AwayFromBaseline);
        Assert.AreEqual(absent,silent);
    }

    [STATestMethod]
    public void SignedPeakDrawsOnlyInTheCorrespondingTimeBin()
    {
        var values=new float[SongWaveformCapture.ValueCount];
        values[8]=-.78f;
        values[9]=.63f;
        var left=Ink(values);
        Assert.IsTrue(left.LeftOfCentre>20);
        Assert.AreEqual(0,left.RightOfCentre);
        Array.Clear(values);
        values[48]=-.38f;
        values[49]=.61f;
        var right=Ink(values);
        Assert.IsTrue(right.RightOfCentre>20);
        Assert.AreEqual(0,right.LeftOfCentre);
    }

    [STATestMethod]
    public void EqualRenderedPeakGroupsNeverReinvalidate()
    {
        var element = new PanelMelodyStage();
        float[] first = new float[SongWaveformCapture.ValueCount];
        first[0] = -.7f;
        Assert.IsTrue(element.SetSongWaveform(first));
        Assert.IsFalse(element.SetSongWaveform(first));
        float[] same = new float[SongWaveformCapture.ValueCount];
        // Opposite sign and another time sample in the same rendered bar.
        same[3] = .7f;
        same[5] = .42f;
        Assert.IsFalse(element.SetSongWaveform(same));
        same[5] = .8f;
        Assert.IsTrue(element.SetSongWaveform(same));
        same[5] = 0;
        same[9] = .8f; // Moves the larger peak to the next rendered group.
        Assert.IsTrue(element.SetSongWaveform(same));
        Assert.IsFalse(element.SetSongWaveform(same));
    }

    [STATestMethod]
    public void EnteringResettingAndClearingWaveformRemainDistinct()
    {
        var element = new PanelMelodyStage();
        var silent = new float[SongWaveformCapture.ValueCount];
        Assert.IsTrue(element.SetSongWaveform([]));
        Assert.IsFalse(element.SetSongWaveform(silent));
        element.ClearSongWaveform();
        Assert.IsTrue(element.SetSongWaveform(silent));
        silent[1] = .75f;
        Assert.IsTrue(element.SetSongWaveform(silent));
        Assert.IsTrue(element.SetSongWaveform([]));
        Assert.IsFalse(element.SetSongWaveform([]));

        // The opacity predicate is tracked independently from the heights.
        // A defensive check even for malformed input with reversed signs.
        silent[1] = -.75f;
        Assert.IsTrue(element.SetSongWaveform(silent));
        Assert.IsFalse(element.SetSongWaveform(silent));
        Assert.IsTrue(element.SetSongWaveform([]));
    }

}