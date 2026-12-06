using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DevLink.DevicePortal;

namespace DevLink.App.Rendering;

/// <summary>
/// Turns the Device Portal screenshot endpoint into a live view.
/// Keeps up to <see cref="InFlight"/> requests overlapping (the console serves them concurrently),
/// decodes PNGs off the UI thread into a reused pixel buffer and blits into one WriteableBitmap,
/// so steady-state rendering allocates no new WPF bitmaps.
/// </summary>
public sealed class FramePump(DevicePortalClient client, Action<string> onError)
{
    // The console occasionally takes ~250 ms on one screenshot; 4 outstanding requests hide those stalls.
    const int InFlight = 4;

    public WriteableBitmap? Bitmap { get; private set; }
    public event Action<WriteableBitmap>? BitmapCreated;

    /// <summary>0 = unlimited.</summary>
    public int MaxFps { get; set; } = 60;
    /// <summary>Width in device pixels the frame is shown at. 0 = native. Smaller frames decode faster and use less memory.</summary>
    public int TargetWidth { get; set; }
    public double Fps { get; private set; }
    /// <summary>Request start to pixels on screen, ms (median of recent frames).</summary>
    public double LatencyMs { get; private set; }
    public long Issued => _nextSeq;
    public long Dropped { get; private set; }

    CancellationTokenSource? _cts;
    long _nextSeq, _shownSeq;
    readonly object _gate = new();
    byte[]? _spare;
    readonly Queue<long> _shownAt = new();
    readonly double[] _lat = new double[15]; int _latIdx;

    public bool Running => _cts != null;

    public void Start()
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        TimeBeginPeriod(1); // 1 ms timer while streaming so frame pacing is accurate; released in Stop()
        new Thread(() => Schedule(ct)) { IsBackground = true, Name = "DevLink frame scheduler" }.Start();
    }

    public void Stop()
    {
        if (_cts != null) TimeEndPeriod(1);
        _cts?.Cancel();
        _cts = null;
        Fps = 0;
    }

    /// <summary>
    /// One scheduler issues requests against absolute deadlines (or as fast as possible when uncapped),
    /// with at most <see cref="InFlight"/> outstanding. Timer overshoot (Windows rounds waits up to its
    /// tick) is repaid on the next frame, so the average rate matches the cap.
    /// </summary>
    void Schedule(CancellationToken ct)
    {
        using var slots = new SemaphoreSlim(InFlight, InFlight);
        long next = Stopwatch.GetTimestamp();
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var sw0 = Stopwatch.GetTimestamp();
                slots.Wait(ct);
                SlotWaitMs += Stopwatch.GetElapsedTime(sw0).TotalMilliseconds;
                int fps = MaxFps;
                if (fps > 0)
                {
                    long period = Stopwatch.Frequency / fps;
                    next += period;
                    long now = Stopwatch.GetTimestamp();
                    if (next < now - 2 * period) next = now; // fell far behind (network stall); don't burst
                    // Thread.Sleep(1) honours the 1 ms timer period set in Start(); Task.Delay does not.
                    while (Stopwatch.GetTimestamp() < next && !ct.IsCancellationRequested) Thread.Sleep(1);
                }
                if (_failures > 0) ct.WaitHandle.WaitOne(Math.Min(5000, 250 * _failures)); // back off when the console drops
                var t = Stopwatch.GetTimestamp();
                if (_lastIssue != 0) MaxGapMs = Math.Max(MaxGapMs, (t - _lastIssue) * 1000.0 / Stopwatch.Frequency);
                _lastIssue = t;
                _ = FetchOneAsync(slots, ct);
            }
        }
        catch (OperationCanceledException) { }
        // Let in-flight fetches finish releasing before the semaphore is disposed.
        for (int i = 0; i < InFlight; i++) slots.Wait(TimeSpan.FromSeconds(5));
    }
    int _failures;
    long _lastIssue;
    /// <summary>Diagnostics for DEVLINK_BENCH; reset by the reader.</summary>
    public double MaxGapMs, MaxFetchMs, SlotWaitMs;

    async Task FetchOneAsync(SemaphoreSlim slots, CancellationToken ct)
    {
        try
        {
            var start = Stopwatch.GetTimestamp();
            long seq = Interlocked.Increment(ref _nextSeq);
            var png = await client.GetScreenshotAsync(ct);
            var (pixels, w, h, stride) = Decode(png);
            await Application.Current.Dispatcher.InvokeAsync(() => Present(seq, pixels, w, h, stride, start),
                System.Windows.Threading.DispatcherPriority.Render, ct);
            _failures = 0;
            MaxFetchMs = Math.Max(MaxFetchMs, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (Interlocked.Increment(ref _failures) == 3)
                _ = Application.Current.Dispatcher.BeginInvoke(() => onError(ex.Message));
        }
        finally
        {
            try { slots.Release(); } catch (ObjectDisposedException) { }
        }
    }
    (byte[] pixels, int w, int h, int stride) Decode(byte[] png)
    {
        // No cache: WIC streams decode -> scale -> convert straight into our buffer.
        using var ms = new MemoryStream(png, false);
        var dec = new PngBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
        BitmapSource src = dec.Frames[0];
        int tw = TargetWidth;
        if (tw > 0 && tw < src.PixelWidth)
        {
            double s = (double)tw / src.PixelWidth;
            src = new TransformedBitmap(src, new ScaleTransform(s, s));
        }
        if (src.Format != PixelFormats.Bgr32 && src.Format != PixelFormats.Bgra32)
            src = new FormatConvertedBitmap(src, PixelFormats.Bgr32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight, stride = w * 4;
        byte[]? buf;
        lock (_gate) { buf = _spare; _spare = null; }
        if (buf == null || buf.Length != stride * h) buf = new byte[stride * h];
        src.CopyPixels(buf, stride, 0);
        return (buf, w, h, stride);
    }
    [System.Runtime.InteropServices.DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] static extern uint TimeBeginPeriod(uint ms);
    [System.Runtime.InteropServices.DllImport("winmm.dll", EntryPoint = "timeEndPeriod")] static extern uint TimeEndPeriod(uint ms);

    void Present(long seq, byte[] pixels, int w, int h, int stride, long startTicks)
    {
        try
        {
            if (seq < _shownSeq || _cts == null) { Dropped++; return; } // an older frame arriving late; drop it
            _shownSeq = seq;
            if (Bitmap == null || Bitmap.PixelWidth != w || Bitmap.PixelHeight != h)
            {
                Bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null);
                BitmapCreated?.Invoke(Bitmap);
            }
            Bitmap.WritePixels(new Int32Rect(0, 0, w, h), pixels, stride, 0);

            var now = Stopwatch.GetTimestamp();
            _lat[_latIdx++ % _lat.Length] = (now - startTicks) * 1000.0 / Stopwatch.Frequency;
            var sorted = _lat.Where(x => x > 0).OrderBy(x => x).ToArray();
            LatencyMs = sorted.Length > 0 ? sorted[sorted.Length / 2] : 0;
            _shownAt.Enqueue(now);
            while (_shownAt.Count > 0 && now - _shownAt.Peek() > Stopwatch.Frequency) _shownAt.Dequeue();
            Fps = _shownAt.Count;
        }
        finally
        {
            lock (_gate) _spare = pixels; // recycle buffer for the next decode
        }
    }
}
