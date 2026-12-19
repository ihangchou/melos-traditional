using AFMediaBar.Classes.Services;
using AFMediaBar.Classes.Services.Audio;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AFMediaBar.Layout.Tests;

[TestClass]
public sealed class SongWaveformCaptureTests
{
    [TestMethod]
    public void SignedEnvelopePreservesChronologicalWindowsAndAmplitude()
    {
        float[] ring = [0.22f, -0.18f, -0.62f, 0.41f, 0.12f, 0.11f, -0.16f, -0.05f];
        float[] values = new float[8];
        SongWaveformCapture.ReadEnvelope(ring, 2, values);
        CollectionAssert.AreEqual(new[] { -.62f, .41f, 0, .12f, -.16f, 0, -.18f, .22f }, values);
    }

    [TestMethod]
    public void NoTrustedSourceOrPausedNeverRequestsAudioAndClearsOutput()
    {
        int lookups = 0;
        using var capture = new SongWaveformCapture(() => { lookups++; return 0; });
        var values = Enumerable.Repeat(1f, SongWaveformCapture.ValueCount).ToArray();
        Assert.IsFalse(capture.Read("chrome.exe", true, values));
        Assert.IsTrue(values.All(v => v == 0f));
        Array.Fill(values, 1f);
        Assert.IsFalse(capture.Read(AppleMusicTimeline.SourceId, false, values));
        Assert.IsTrue(values.All(v => v == 0f));
        Assert.AreEqual(0, lookups);
    }

    [TestMethod]
    public void LiveAppleMusicProbeWhenExplicitlyEnabled()
    {
        if (Environment.GetEnvironmentVariable("MELOS_TEST_LIVE_APPLE_WAVEFORM") != "1") return;
        var volume = new ApplicationVolumeService(new MediaSourceProcessResolver(), null!, new AudioProcessInfoService());
        var route = volume.GetAudibleAppleMusicProcess();
        Assert.IsTrue(route != 0, "No unmuted, unambiguous Apple Music render route in the test session.");
        using var capture = new SongWaveformCapture(volume.GetAudibleAppleMusicProcess);
        var values = new float[SongWaveformCapture.ValueCount];
        var end = DateTime.UtcNow.AddSeconds(5);
        bool signal = false;
        while (DateTime.UtcNow < end)
        {
            if (capture.Read(AppleMusicTimeline.SourceId, true, values) && values.Any(value => Math.Abs(value) > .001))
            {
                Console.WriteLine($"Verified signed PCM envelope from Apple process {route}; {values.Count(value => value != 0)} samples.");
                signal = true;
                break;
            }
            Thread.Sleep(25);
        }
        Assert.IsTrue(signal, $"No exposed PCM from the identified Apple Music route {route}: {capture.Status}.");
        Assert.IsFalse(capture.Read(AppleMusicTimeline.SourceId, false, values));
        Assert.IsTrue(values.All(value => value == 0f));
    }
}
