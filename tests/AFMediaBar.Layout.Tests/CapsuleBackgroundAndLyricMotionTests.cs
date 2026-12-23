using AFMediaBar.Classes.Settings;
using AFMediaBar.Views.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class CapsuleBackgroundAndLyricMotionTests
{
    [TestMethod]
    [DataRow(75, 60)]
    [DataRow(90, 60)]
    [DataRow(144, 60)]
    [DataRow(240, 60)]
    [DataRow(60, 45)]
    [DataRow(144, 30)]
    public void Bug684_LyricFramesKeepTheBudgetAcrossFractionalDisplayRates(int refresh, int rate)
    {
        var clock = new TaskbarFullPanelWindow.LyricFrameClock();
        long second = System.Diagnostics.Stopwatch.Frequency;
        int shown = 0, last = -1;
        for (int i = 0; i < 2 * refresh; i++)
        {
            long now = second * i / refresh;
            if (!clock.Take(now, rate)) continue;
            if (last >= 0)
                Assert.IsTrue(i - last <= (int)Math.Ceiling((double)refresh / rate));
            shown++;
            last = i;
        }
        Assert.AreEqual(rate * 2, shown);
        Assert.IsTrue(clock.Take(10 * second, rate));
        Assert.IsFalse(clock.Take(10 * second + 1, rate), "No catch-up burst after suspension.");
        Assert.IsTrue(clock.Take(11 * second, 45));
        Assert.IsTrue(clock.Take(11 * second + second / 60, 60), "A new glide must not inherit the sweep deadline.");
    }

    [TestMethod]
    public void CapsuleBackgroundModeDefaultsToTransparentAndNormalizesInvalidValues()
    {
        var defaults = TaskbarExperienceSettings.Default;
        Assert.AreEqual(CapsuleBackgroundMode.Transparent, defaults.CapsuleBackgroundMode);

        var albumMode = (defaults with { CapsuleBackgroundMode = CapsuleBackgroundMode.AlbumColor }).Normalize();
        Assert.AreEqual(CapsuleBackgroundMode.AlbumColor, albumMode.CapsuleBackgroundMode);

        var invalid = (defaults with { CapsuleBackgroundMode = (CapsuleBackgroundMode)999 }).Normalize();
        Assert.AreEqual(CapsuleBackgroundMode.Transparent, invalid.CapsuleBackgroundMode);
    }

    [TestMethod]
    public void LyricSpringProgressHitsExactEndpointsWithControlledBuoyantOvershoot()
    {
        Assert.AreEqual(0.0, TaskbarFullPanelWindow.EvaluateLyricSpringProgress(0.0), 1e-9);
        Assert.AreEqual(0.0, TaskbarFullPanelWindow.EvaluateLyricSpringProgress(-0.2), 1e-9);
        Assert.AreEqual(1.0, TaskbarFullPanelWindow.EvaluateLyricSpringProgress(1.0), 1e-9);
        Assert.AreEqual(1.0, TaskbarFullPanelWindow.EvaluateLyricSpringProgress(1.4), 1e-9);

        double peak = 0.0;
        for (int i = 1; i < 100; i++)
        {
            double value = TaskbarFullPanelWindow.EvaluateLyricSpringProgress(i / 100.0);
            Assert.IsTrue(double.IsFinite(value), $"Non-finite spring value at step {i}");
            Assert.IsTrue(value >= 0.0, $"Spring value went negative ({value}) at step {i}");
            if (value > peak) peak = value;
        }

        // Light underdamped spring settles smoothly with a gentle, controlled overshoot (1% - 6%).
        Assert.IsTrue(peak > 1.005 && peak < 1.07, $"Expected gentle buoyant overshoot in (1.005, 1.07), got {peak:F4}");
    }
}
