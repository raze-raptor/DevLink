# Performance

These figures were measured with the release build on Windows 10 22H2, with an Xbox Series S on wired Ethernet showing a mostly static app UI.

| Metric | Result |
|---|---|
| Startup to first window | 0.75–1.0 s (cold start, installed build) |
| Memory while streaming | ~120 MB private, ~185 MB working set |
| .NET managed heap | 5–10 MB |
| Live view at 60 fps cap (default) | ~35 fps |
| Live view at 30 fps cap | ~22 fps |
| Live view uncapped | 90–130 fps |
| Request to frame on screen | ~20 ms median |
| Sending an input event | < 1 ms |
| Button press to visible change on screen | ~350 ms median (includes the console's UI animation and one screenshot round trip) |

## Why the frame rate is below the cap

The console's screenshot endpoint stalls for about 250 ms roughly once a second, no matter how many requests are in flight. DevLink keeps 4 requests outstanding and schedules them against fixed deadlines, but frames can't be fetched while the console is paused. Busy, detailed screens compress less well as PNG and may stream more slowly.

## What DevLink already does

- It decodes frames on a background thread at the size they're displayed (WIC scaler), not at full 1080p.
- It writes into a single reused `WriteableBitmap` with a recycled pixel buffer, so steady streaming doesn't allocate new bitmaps.
- It streams only when the Console tab is visible and the window isn't minimised.
- It drops frames that arrive out of order.
- It uses a 1 ms system timer only while streaming.
- It's published with ReadyToRun. Invariant globalization is not used, because WPF text input needs culture data.

## Benchmarking

```powershell
$env:DEVLINK_BENCH = "1"; $env:DEVLINK_FPS = "60"   # 0 = uncapped
.\artifacts\DevLink\DevLink.exe
# every second writes fps, latency, memory, request counts and stall statistics to %LOCALAPPDATA%\DevLink\devlink.log
```

`tools/DevLink.Probe` measures the raw endpoint, without any rendering.

## Ideas for better video

Native video streaming would need a capture path on the console (for example a companion app using `Windows.Graphics.Capture` that streams H.264). That's a larger project and contributions are welcome. Until then, the screenshot stream is the only capture path available through Device Portal.
