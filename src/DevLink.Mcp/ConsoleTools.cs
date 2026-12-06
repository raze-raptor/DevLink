using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DevLink.DevicePortal;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace DevLink.Mcp;

/// <summary>
/// Every tool the desktop app offers, plus raw Device Portal access, for AI agents.
/// Add a tool: write a public method with [McpServerTool] and a [Description]; it is discovered automatically.
/// </summary>
[McpServerToolType]
public sealed class ConsoleTools(ConsoleSession s)
{
    // ---- Information -------------------------------------------------------

    [McpServerTool(Name = "console_info", ReadOnly = true), Description("Console name, platform (e.g. Xbox Series S) and OS build.")]
    public async Task<OsInfo> ConsoleInfo(CancellationToken ct) => await s.Client.GetOsInfoAsync(ct);

    [McpServerTool(Name = "list_apps", ReadOnly = true), Description("Installed apps/packages. Optional case-insensitive filter on name or package name.")]
    public async Task<IEnumerable<object>> ListApps(string? filter = null, CancellationToken ct = default) =>
        (await s.Client.GetInstalledPackagesAsync(ct))
            .Where(a => filter == null || a.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                                       || a.PackageFullName.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.DisplayName)
            .Select(a => new { name = a.DisplayName, a.PackageFullName, a.PackageFamilyName, a.PackageRelativeId });

    [McpServerTool(Name = "screenshot", ReadOnly = true),
     Description("Capture the console screen as PNG. max_width scales it down (default 1280) to save tokens; 0 = full resolution.")]
    public async Task<ImageContentBlock> Screenshot(int max_width = 1280, CancellationToken ct = default)
    {
        var png = await s.Client.GetScreenshotAsync(ct);
        if (max_width > 0) png = Downscale(png, max_width);
        return ImageContentBlock.FromBytes(png, "image/png");
    }

    // ---- Controller input --------------------------------------------------

    const string Buttons = "A, B, X, Y, DPadUp, DPadDown, DPadLeft, DPadRight, Menu, View, LeftShoulder, RightShoulder, LeftTrigger, RightTrigger, LeftThumbButton, RightThumbButton";

    [McpServerTool(Name = "press_buttons"),
     Description("Press and release controller buttons in order. Buttons: " + Buttons +
                 ". Example: [\"DPadDown\",\"DPadDown\",\"A\"]. hold_ms = how long each is held, gap_ms = pause between presses. Take a screenshot afterwards to see the result.")]
    public async Task<string> PressButtons(string[] buttons, int hold_ms = 80, int gap_ms = 250, CancellationToken ct = default)
    {
        var parsed = buttons.Select(Parse).ToList();
        var input = await s.InputAsync(ct);
        foreach (var b in parsed)
        {
            await input.SendAsync(b, true, ct);
            await Task.Delay(Math.Clamp(hold_ms, 20, 10_000), ct);
            await input.SendAsync(b, false, ct);
            await Task.Delay(Math.Clamp(gap_ms, 0, 10_000), ct);
        }
        return $"Pressed {string.Join(", ", parsed)}";
    }

    [McpServerTool(Name = "set_button"),
     Description("Hold (down=true) or release (down=false) one button, for long presses or combinations. Always release what you hold. Buttons: " + Buttons)]
    public async Task<string> SetButton(string button, bool down, CancellationToken ct = default)
    {
        var b = Parse(button);
        await (await s.InputAsync(ct)).SendAsync(b, down, ct);
        return $"{b} {(down ? "down" : "up")}";
    }

    static GamepadButton Parse(string name) =>
        Enum.TryParse<GamepadButton>(name.Replace(" ", "").Replace("_", ""), true, out var b) ? b
        : throw new ModelContextProtocol.McpException($"Unknown button '{name}'. Valid: {Buttons}");

    // ---- Apps --------------------------------------------------------------

    [McpServerTool(Name = "launch_app"), Description("Launch an installed app by name, family name or full package name.")]
    public async Task<string> LaunchApp(string app, CancellationToken ct = default)
    {
        var p = await s.FindAppAsync(app, ct);
        await s.Client.LaunchAsync(p, ct);
        return $"Launched {p.DisplayName}";
    }

    [McpServerTool(Name = "stop_app"), Description("Terminate a running app.")]
    public async Task<string> StopApp(string app, CancellationToken ct = default)
    {
        var p = await s.FindAppAsync(app, ct);
        await s.Client.TerminateAsync(p, ct);
        return $"Stopped {p.DisplayName}";
    }

    [McpServerTool(Name = "install_package", Destructive = false),
     Description("Install an .appx/.msix/.appxbundle/.msixbundle from a path on this PC. Waits for the install to finish (up to 10 minutes).")]
    public async Task<string> InstallPackage(string path, CancellationToken ct = default)
    {
        if (!File.Exists(path)) throw new ModelContextProtocol.McpException($"Package not found on this PC: {path}");
        await s.Client.InstallAsync(path, ct);
        var until = DateTime.UtcNow.AddMinutes(10);
        while (DateTime.UtcNow < until)
        {
            var st = await s.Client.GetInstallStateAsync(ct);
            if (st != null) return st.Success ? $"Installed {Path.GetFileName(path)}" : throw new ModelContextProtocol.McpException($"Install failed: {st.Reason} (0x{st.Code:X8})");
            await Task.Delay(1000, ct);
        }
        throw new ModelContextProtocol.McpException("Install did not finish within 10 minutes.");
    }

    [McpServerTool(Name = "uninstall_app", Destructive = true), Description("Uninstall an app and its data from the console.")]
    public async Task<string> UninstallApp(string app, CancellationToken ct = default)
    {
        var p = await s.FindAppAsync(app, ct);
        await s.Client.UninstallAsync(p, ct);
        return $"Uninstalled {p.DisplayName} ({p.PackageFullName})";
    }

    // ---- Power -------------------------------------------------------------

    [McpServerTool(Name = "restart_console", Destructive = true), Description("Restart the console. It is unreachable for about a minute.")]
    public async Task<string> Restart(CancellationToken ct) { await s.Client.RestartAsync(ct); return "Restart requested"; }

    [McpServerTool(Name = "shutdown_console", Destructive = true),
     Description("Shut the console down. It cannot be turned back on remotely.")]
    public async Task<string> Shutdown(CancellationToken ct) { await s.Client.ShutdownAsync(ct); return "Shutdown requested"; }

    // ---- Everything else ---------------------------------------------------

    [McpServerTool(Name = "device_portal_request", Destructive = true),
     Description("Raw Windows Device Portal REST call for anything not covered by other tools (e.g. GET api/resourcemanager/processes, GET api/os/devicefamily, GET api/networking/ipconfig). " +
                 "path is relative, e.g. 'api/os/info'. method: GET, POST, PUT or DELETE. body is optional text/JSON. Returns status and response text (truncated to 20000 chars).")]
    public async Task<string> DevicePortalRequest(string method, string path, string? body = null, CancellationToken ct = default)
    {
        var m = new HttpMethod(method.ToUpperInvariant());
        using var content = body == null ? null : new StringContent(body, Encoding.UTF8, "application/json");
        try
        {
            using var res = await s.Client.SendRawAsync(m, path.TrimStart('/'), ct, content);
            var text = await res.Content.ReadAsStringAsync(ct);
            return $"{(int)res.StatusCode} {res.StatusCode}\n{(text.Length > 20000 ? text[..20000] + "\n[truncated]" : text)}";
        }
        catch (DevicePortalException ex) { return ex.Message; }
        catch (HttpRequestException ex) { throw new ModelContextProtocol.McpException("Console unreachable: " + ex.Message); }
    }

    static byte[] Downscale(byte[] png, int maxWidth)
    {
        using var ms = new MemoryStream(png, false);
        BitmapSource src = new PngBitmapDecoder(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        if (src.PixelWidth <= maxWidth) return png;
        double k = (double)maxWidth / src.PixelWidth;
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(new TransformedBitmap(src, new ScaleTransform(k, k))));
        using var outMs = new MemoryStream();
        enc.Save(outMs);
        return outMs.ToArray();
    }
}
