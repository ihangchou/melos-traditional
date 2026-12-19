using System.Runtime.InteropServices;
using System.Text;
using AFMediaBar.Classes.Services.Audio;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32.SafeHandles;

namespace AFMediaBar.Classes.Services;

/// <summary>Only the selected, audible local Apple Music process; never an endpoint mix or a recording.</summary>
internal sealed class SongWaveformCapture : IDisposable
{
    internal const int PointCount = 32;
    internal const int ValueCount = PointCount * 2;
    private const int FramesPerPoint = 64;
    private const int RingSize = PointCount * FramesPerPoint;
    private const uint Silent = 2;
    private const uint Discontinuity = 1;
    private static readonly Guid ClientId = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
    private static readonly Guid CaptureId = new("C8ADBD64-E71E-48A0-A4DE-185C395CD317");

    private readonly AudioCapturePump _pump;
    private readonly Func<uint> _findAudiblePid;
    private readonly float[] _ring = new float[RingSize];
    private IAudioClient? _client;
    private ICaptureClient? _capture;
    private EventWaitHandle? _packetEvent;
    private uint _pid;
    private int _write;
    private int _count;
    private long _lastPacket;
    private long _nextRouteCheck;
    private long _retry;
    private uint _reportedPid;
    private volatile string _status = "awaiting playback";
    internal string Status => _status;

    internal SongWaveformCapture(Func<uint>? findAudiblePid = null)
    {
        _findAudiblePid = findAudiblePid ?? (() => App.Services.GetRequiredService<ApplicationVolumeService>().GetAudibleAppleMusicProcess());
        _pump = new AudioCapturePump(Sample, Release, 320);
    }

    internal bool Read(string? sourceId, bool playing, Span<float> values)
    {
        if (values.Length < ValueCount) throw new ArgumentException(nameof(values));
        if (playing && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20438) &&
            string.Equals(sourceId, AppleMusicTimeline.SourceId, StringComparison.OrdinalIgnoreCase))
            return _pump.Read(AudioCapturePump.Waveform, values[..ValueCount], out _);
        values.Clear();
        _pump.Reset();
        return false;
    }

    private void Sample(int slot, AudioCapturePump.Frame frame)
    {
        if (slot != AudioCapturePump.Waveform) return;
        try
        {
            long now = Environment.TickCount64;
            if (now >= _nextRouteCheck)
            {
                uint pid = _findAudiblePid();
                if (pid != _pid)
                {
                    Release();
                    _pid = pid;
                    _retry = 0;
                }
                _nextRouteCheck = now + 150;
            }
            if (_pid == 0) { _status = "no trusted audible route"; return; }
            if (now < _retry) return;
            if (_capture is null && !Start(_pid))
            {
                CloseStream();
                _retry = now + 2_000;
                return;
            }
            Drain();
            if (_count != RingSize || now - _lastPacket > 80)
            {
                _status = "no current audio packet";
                return;
            }
            ReadEnvelope(_ring, _write, frame.Bands.AsSpan(0, ValueCount));
            frame.Available = true;
            _status = "PCM packet accepted";
            if (_reportedPid != _pid)
            {
                foreach (float value in frame.Bands.AsSpan(0, ValueCount))
                {
                    if (Math.Abs(value) <= .001f) continue;
                    _reportedPid = _pid;
                    AppLogService.Current?.Info("SongWaveform", $"First non-silent PCM envelope from verified Apple Music process {_pid}");
                    break;
                }
            }
        }
        catch
        {
            CloseStream();
            _retry = Environment.TickCount64 + 2_000;
        }
    }

    /// <summary>Chronological waveform min/max, independent of sign, level or frequency.</summary>
    internal static void ReadEnvelope(ReadOnlySpan<float> ring, int next, Span<float> envelope)
    {
        int stride = ring.Length / (envelope.Length / 2);
        for (int i = 0; i < envelope.Length; i += 2)
        {
            float low = 0, high = 0;
            for (int j = 0; j < stride; j++)
            {
                float sample = ring[next];
                if (++next == ring.Length) next = 0;
                low = Math.Min(low, sample);
                high = Math.Max(high, sample);
            }
            envelope[i] = low;
            envelope[i + 1] = high;
        }
    }

    private bool Start(uint pid)
    {
        if (!IsAppleMusicProcess(pid)) return false; // Recheck immediately before opening; never open an unknown PID.
        var activation = new ActivationCompletion(pid);
        var iid = ClientId;
        int hr = ActivateAudioInterfaceAsync(@"VAD\Process_Loopback", ref iid, activation.Variant, activation, out var operation);
        try
        {
            if (hr < 0) { activation.Free(); _status = $"Process activation returned 0x{hr:X8}"; return false; }
            _client = activation.WaitForClient();
            if (_client is null) { _status = $"Process activation callback 0x{activation.ResultCode:X8}"; return false; }
        }
        finally { ReleaseCom(operation); }

        // Microsoft's documented process-loopback sample uses a fixed stereo PCM16 format.
        var format = new WaveFormat { Tag = 1, Channels = 2, Rate = 44100, AverageBytes = 176400, Block = 4, Bits = 16 };
        const uint loopbackWithPcmConversion = 0x00020000 | 0x00040000 | 0x80000000;
        var captureId = CaptureId;
        if ((hr = _client.Initialize(0, loopbackWithPcmConversion, 0, 0, ref format, 0)) < 0 ||
            _client.GetService(ref captureId, out var capture) < 0)
            return false;
        _capture = capture as ICaptureClient;
        if (_capture is null)
        {
            ReleaseCom(capture);
            return false;
        }
        _packetEvent = new EventWaitHandle(false, EventResetMode.AutoReset);
        return _client.SetEventHandle(_packetEvent.SafeWaitHandle.DangerousGetHandle()) >= 0 && _client.Start() >= 0;
    }

    private void Drain()
    {
        var capture = _capture!;
        for (int packet = 0; packet < 32; packet++)
        {
            Marshal.ThrowExceptionForHR(capture.GetNextPacketSize(out uint available));
            if (available == 0) return;
            Marshal.ThrowExceptionForHR(capture.GetBuffer(out nint data, out uint frames, out uint flags, out _, out _));
            try
            {
                if ((flags & Discontinuity) != 0) { _count = 0; _write = 0; }
                for (uint i = frames > RingSize ? frames - RingSize : 0; i < frames; i++)
                {
                    float sample = 0;
                    if (data != 0 && (flags & Silent) == 0)
                    {
                        int left = Marshal.ReadInt16(data, (int)i * 4);
                        int right = Marshal.ReadInt16(data, (int)i * 4 + 2);
                        // Keep the signed louder sample, so opposite-phase stereo does not disappear.
                        sample = (Math.Abs(left) >= Math.Abs(right) ? left : right) / 32768f;
                    }
                    _ring[_write] = sample;
                    if (++_write == RingSize) _write = 0;
                    _count = Math.Min(_count + 1, RingSize);
                }
                _lastPacket = Environment.TickCount64;
            }
            finally { Marshal.ThrowExceptionForHR(capture.ReleaseBuffer(frames)); }
        }
    }

    private void CloseStream()
    {
        try { _client?.Stop(); } catch { }
        ReleaseCom(_capture); _capture = null;
        ReleaseCom(_client); _client = null;
        _packetEvent?.Dispose(); _packetEvent = null;
        Array.Clear(_ring);
        _write = _count = 0;
        _lastPacket = 0;
    }

    private void Release()
    {
        CloseStream();
        _pid = 0;
        _nextRouteCheck = _retry = 0;
    }

    public void Dispose() => _pump.Dispose();

    private static void ReleaseCom(object? instance)
    {
        if (instance is not null && Marshal.IsComObject(instance)) Marshal.ReleaseComObject(instance);
    }

    internal static bool IsAppleMusicProcess(uint pid)
    {
        if (pid == 0) return false;
        using var handle = OpenProcess(0x1000, false, pid);
        if (handle.IsInvalid) return false;
        uint length = 130;
        var appId = new StringBuilder((int)length);
        if (GetApplicationUserModelId(handle, ref length, appId) == 0 &&
            string.Equals(appId.ToString(), AppleMusicTimeline.SourceId, StringComparison.OrdinalIgnoreCase))
            return true;
        length = 130;
        appId.Clear();
        if (GetPackageFamilyName(handle, ref length, appId) != 0 ||
            !string.Equals(appId.ToString(), "AppleInc.AppleMusicWin_nzyj5cx40ttqa", StringComparison.OrdinalIgnoreCase))
            return false;
        // Apple's own packaged audio helper can own the audible route, even
        // when the transport metadata belongs to AppleMusic.exe.
        string? executable = new AudioProcessInfoService().GetProcessName(pid);
        return executable is not null &&
            (executable.Equals("AppleMusic", StringComparison.OrdinalIgnoreCase) ||
             executable.Equals("AMPLibraryAgent", StringComparison.OrdinalIgnoreCase));
    }

    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetApplicationUserModelId(SafeProcessHandle process, ref uint length, StringBuilder appId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackageFamilyName(SafeProcessHandle process, ref uint length, StringBuilder packageFamily);
    [DllImport("mmdevapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int ActivateAudioInterfaceAsync(string path, ref Guid iid, nint activation,
        IActivationCompletion callback, out IActivationOperation? operation);

    [StructLayout(LayoutKind.Sequential)]
    private struct ActivationParams { internal uint Kind, Pid, Mode; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BlobVariant { internal ushort Vt, R1, R2, R3; internal uint Size; internal nint Bytes; }
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormat { internal ushort Tag, Channels; internal uint Rate, AverageBytes; internal ushort Block, Bits, Extra; }

    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivationCompletion { [PreserveSig] int ActivateCompleted(IActivationOperation operation); }
    [ComImport, Guid("00000094-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAgileObject { }
    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivationOperation
    {
        [PreserveSig] int GetActivateResult(out int result, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class ActivationCompletion : IActivationCompletion, IAgileObject
    {
        private readonly object _gate = new();
        private nint _variant, _params;
        private IAudioClient? _result;
        private bool _done, _abandoned;
        internal nint Variant => _variant;
        internal int ResultCode { get; private set; } = unchecked((int)0x800705B4);

        internal ActivationCompletion(uint pid)
        {
            try
            {
                _params = Marshal.AllocHGlobal(Marshal.SizeOf<ActivationParams>());
                Marshal.StructureToPtr(new ActivationParams { Kind = 1, Pid = pid, Mode = 0 }, _params, false);
                _variant = Marshal.AllocHGlobal(Marshal.SizeOf<BlobVariant>());
                Marshal.StructureToPtr(new BlobVariant { Vt = 65, Size = (uint)Marshal.SizeOf<ActivationParams>(), Bytes = _params }, _variant, false);
            }
            catch { Free(); throw; }
        }

        internal IAudioClient? WaitForClient()
        {
            lock (_gate)
            {
                if (!_done) Monitor.Wait(_gate, 1_500);
                if (!_done) _abandoned = true;
                var result = _result;
                _result = null;
                return result;
            }
        }

        public int ActivateCompleted(IActivationOperation operation)
        {
            try
            {
                int call = operation.GetActivateResult(out int result, out var instance);
                ResultCode = call < 0 ? call : result;
                if (ResultCode >= 0)
                {
                    lock (_gate)
                    {
                        if (!_abandoned && instance is IAudioClient client) _result = client;
                        else ReleaseCom(instance);
                    }
                }
                else ReleaseCom(instance);
            }
            catch { }
            finally
            {
                lock (_gate)
                {
                    Free();
                    _done = true;
                    Monitor.Pulse(_gate);
                }
            }
            return 0;
        }

        internal void Free()
        {
            if (_variant != 0) { Marshal.FreeHGlobal(_variant); _variant = 0; }
            if (_params != 0) { Marshal.FreeHGlobal(_params); _params = 0; }
        }
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioClient
    {
        [PreserveSig] int Initialize(int share, uint flags, long duration, long period, ref WaveFormat format, nint session);
        [PreserveSig] int GetBufferSize(out uint size);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint padding);
        [PreserveSig] int IsFormatSupported(int share, nint format, out nint closest);
        [PreserveSig] int GetMixFormat(out nint format);
        [PreserveSig] int GetDevicePeriod(out long normal, out long minimum);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(nint handle);
        [PreserveSig] int GetService(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICaptureClient
    {
        [PreserveSig] int GetBuffer(out nint data, out uint frames, out uint flags, out ulong pos, out ulong time);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
}
