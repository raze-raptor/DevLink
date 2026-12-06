// DevLink.Probe — hardware integration check against a real console.
//   setup : prompt for address/credentials, accept certificate, save profile (DPAPI)
//   (none): read-only checks + benchmarks (os info, packages, screenshot latency, input socket connect)
//   tap X : additionally tap gamepad button X (changes console state)
using System.Diagnostics;
using DevLink.DevicePortal;

var profile = ConsoleProfile.Load();
if (args.FirstOrDefault() == "setup" || profile == null)
{
    profile = new ConsoleProfile();
    Console.Write("Console address (IP or host): "); profile.Address = Console.ReadLine()!.Trim();
    Console.Write("Username: "); profile.Username = Console.ReadLine()!.Trim();
    Console.Write("Password: "); profile.SetPassword(ReadSecret());
    using var probe = profile.CreateClient();
    try { await probe.GetMachineNameAsync(); }
    catch (HttpRequestException) when (probe.PresentedThumbprint != null)
    {
        Console.WriteLine($"\nConsole presented an untrusted certificate:\n  SHA-1 {probe.PresentedThumbprint}");
        Console.Write("Trust this certificate for this console? [y/N] ");
        if (Console.ReadLine()?.Trim().ToLowerInvariant() != "y") return 1;
        profile.TrustedThumbprint = probe.PresentedThumbprint;
    }
    profile.Save();
    Console.WriteLine("Saved. Press Enter."); Console.ReadLine();
    return 0;
}

using var c = profile.CreateClient();
var sw = Stopwatch.StartNew();
var os = await c.GetOsInfoAsync();
Console.WriteLine($"OS info: {os.OsEdition} {os.OsVersion} [{os.Platform}] ({sw.ElapsedMilliseconds} ms)");

sw.Restart();
var pkgs = await c.GetInstalledPackagesAsync();
Console.WriteLine($"Packages: {pkgs.Count} ({sw.ElapsedMilliseconds} ms)");

var times = new List<long>();
long bytes = 0;
for (int i = 0; i < 10; i++)
{
    sw.Restart();
    bytes = (await c.GetScreenshotAsync()).Length;
    times.Add(sw.ElapsedMilliseconds);
}
times.Sort();
Console.WriteLine($"Screenshot x10: median {times[5]} ms, min {times[0]}, max {times[^1]}, {bytes / 1024} KB, ~{1000.0 / times[5]:F1} fps sequential");

// Parallel pipelining: does the console serve overlapping screenshot requests?
sw.Restart();
await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => c.GetScreenshotAsync()));
Console.WriteLine($"Screenshot x6 parallel: {sw.ElapsedMilliseconds} ms total, ~{6000.0 / sw.ElapsedMilliseconds:F1} fps");

await using var input = profile.CreateInput();
sw.Restart();
await input.ConnectAsync(profile.BaseUri);
Console.WriteLine($"Input socket connected ({sw.ElapsedMilliseconds} ms)");
if (args.FirstOrDefault() == "latency")
{
    // Press -> first changed screenshot. Uses DPadDown then DPadUp to put focus back.
    var results = new List<double>();
    foreach (var (go, back) in new[] { (GamepadButton.DPadDown, GamepadButton.DPadUp), (GamepadButton.DPadUp, GamepadButton.DPadDown) }.SelectMany(x => new[] { x, x }).Take(2))
    {
        foreach (var btn in new[] { go, back })
        {
            var before = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(await c.GetScreenshotAsync()));
            sw.Restart();
            await input.SendAsync(btn, true);
            await Task.Delay(50);
            await input.SendAsync(btn, false);
            while (sw.ElapsedMilliseconds < 3000)
            {
                var now = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(await c.GetScreenshotAsync()));
                if (now != before) { results.Add(sw.Elapsed.TotalMilliseconds); break; }
            }
            if (sw.ElapsedMilliseconds >= 3000) Console.WriteLine($"{btn}: no visible change within 3 s");
            await Task.Delay(400);
        }
    }
    if (results.Count > 0)
        Console.WriteLine($"Input-to-screen: {string.Join(", ", results.Select(r => $"{r:0}"))} ms (median {results.Order().ElementAt(results.Count / 2):0} ms, includes one screenshot round trip)");
}
if (args.FirstOrDefault() == "tap" &&Enum.TryParse<GamepadButton>(args.ElementAtOrDefault(1), true, out var b))
{
    sw.Restart();
    await input.SendAsync(b, true);
    var sendMs = sw.Elapsed.TotalMilliseconds;
    await Task.Delay(100);
    await input.SendAsync(b, false);
    Console.WriteLine($"Tapped {b} (send {sendMs:F2} ms)");
}
return 0;

static string ReadSecret()
{
    var s = new System.Text.StringBuilder();
    for (ConsoleKeyInfo k; (k = Console.ReadKey(true)).Key != ConsoleKey.Enter;)
        if (k.Key == ConsoleKey.Backspace) { if (s.Length > 0) s.Length--; }
        else s.Append(k.KeyChar);
    Console.WriteLine();
    return s.ToString();
}
