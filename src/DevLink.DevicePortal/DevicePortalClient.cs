using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Serialization;

namespace DevLink.DevicePortal;

/// <summary>
/// Minimal client for the Windows Device Portal REST API as exposed by Xbox Developer Mode.
/// Independent of any UI. Add new capabilities as methods here (see docs/EXTENDING.md).
/// </summary>
public sealed class DevicePortalClient : IDisposable
{
    readonly HttpClient _http;
    readonly CookieContainer _cookies = new();

    /// <summary>Thumbprint of the certificate the console presented on the last request.</summary>
    public string? PresentedThumbprint { get; private set; }

    /// <param name="baseAddress">e.g. https://192.0.2.10:11443</param>
    /// <param name="trustedThumbprint">
    /// SHA-1 thumbprint the user has explicitly trusted. Null = reject any certificate that
    /// does not chain to a trusted root (the Xbox's self-signed cert will then fail and
    /// <see cref="PresentedThumbprint"/> tells the UI what to ask the user about).
    /// </param>
    public DevicePortalClient(Uri baseAddress, string username, string password,
        string? trustedThumbprint, HttpMessageHandler? handler = null)
    {
        handler ??= new HttpClientHandler
        {
            CookieContainer = _cookies,
            ServerCertificateCustomValidationCallback = (_, cert, _, errors) =>
            {
                PresentedThumbprint = cert?.GetCertHashString();
                if (errors == System.Net.Security.SslPolicyErrors.None) return true;
                return trustedThumbprint != null && cert != null &&
                       string.Equals(cert.GetCertHashString(), trustedThumbprint, StringComparison.OrdinalIgnoreCase);
            }
        };
        _http = new HttpClient(handler) { BaseAddress = baseAddress, Timeout = TimeSpan.FromSeconds(30) };
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);
    }

    // ---- System -------------------------------------------------------------

    public Task<OsInfo> GetOsInfoAsync(CancellationToken ct = default) =>
        GetJsonAsync<OsInfo>("api/os/info", ct);

    public async Task<string> GetMachineNameAsync(CancellationToken ct = default) =>
        (await GetJsonAsync<MachineName>("api/os/machinename", ct)).ComputerName;

    public Task RestartAsync(CancellationToken ct = default) => SendAsync(HttpMethod.Post, "api/control/restart", ct);
    public Task ShutdownAsync(CancellationToken ct = default) => SendAsync(HttpMethod.Post, "api/control/shutdown", ct);

    // ---- Apps ---------------------------------------------------------------

    public async Task<IReadOnlyList<InstalledPackage>> GetInstalledPackagesAsync(CancellationToken ct = default) =>
        (await GetJsonAsync<PackageList>("api/app/packagemanager/packages", ct)).InstalledPackages;

    public Task LaunchAsync(InstalledPackage pkg, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post,
            $"api/taskmanager/app?appid={B64(pkg.PackageRelativeId)}&package={B64(pkg.PackageFullName)}", ct);

    public Task TerminateAsync(InstalledPackage pkg, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/taskmanager/app?package={B64(pkg.PackageFullName)}", ct);

    public Task UninstallAsync(InstalledPackage pkg, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/app/packagemanager/package?package={Uri.EscapeDataString(pkg.PackageFullName)}", ct);

    /// <summary>Uploads and installs an .appx/.msix/.appxbundle/.msixbundle. Progress via <see cref="GetInstallStateAsync"/>.</summary>
    public async Task InstallAsync(string packagePath, CancellationToken ct = default)
    {
        var name = Path.GetFileName(packagePath);
        await using var fs = File.OpenRead(packagePath);
        using var form = new MultipartFormDataContent { { new StreamContent(fs), name, name } };
        await SendAsync(HttpMethod.Post, $"api/app/packagemanager/package?package={Uri.EscapeDataString(name)}", ct, form);
    }

    /// <summary>Returns null while installing, otherwise the final state.</summary>
    public async Task<InstallState?> GetInstallStateAsync(CancellationToken ct = default)
    {
        using var res = await SendRawAsync(HttpMethod.Get, "api/app/packagemanager/state", ct);
        if (res.StatusCode == HttpStatusCode.NoContent) return null;
        return await res.Content.ReadFromJsonAsync<InstallState>(ct);
    }

    // ---- Display ------------------------------------------------------------

    /// <summary>PNG of the current console screen (Xbox extension endpoint).</summary>
    public async Task<byte[]> GetScreenshotAsync(CancellationToken ct = default)
    {
        using var res = await SendRawAsync(HttpMethod.Get, "ext/screenshot?download=false", ct);
        return await res.Content.ReadAsByteArrayAsync(ct);
    }

    // ---- Plumbing (public so forks can call endpoints not wrapped above) ----

    public async Task<T> GetJsonAsync<T>(string path, CancellationToken ct = default)
    {
        using var res = await SendRawAsync(HttpMethod.Get, path, ct);
        return (await res.Content.ReadFromJsonAsync<T>(ct))!;
    }

    public async Task SendAsync(HttpMethod method, string path, CancellationToken ct = default, HttpContent? body = null)
    {
        using var _ = await SendRawAsync(method, path, ct, body);
    }

    public async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string path, CancellationToken ct = default, HttpContent? body = null)
    {
        var req = new HttpRequestMessage(method, path) { Content = body };
        // WDP rejects state-changing requests without the CSRF token it handed out as a cookie.
        if (method != HttpMethod.Get &&
            _cookies.GetCookies(_http.BaseAddress!)["CSRF-Token"] is { } csrf)
            req.Headers.Add("X-CSRF-Token", csrf.Value);
        var res = await _http.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode)
        {
            var detail = await res.Content.ReadAsStringAsync(ct);
            res.Dispose();
            throw new DevicePortalException(res.StatusCode, path, detail);
        }
        return res;
    }

    internal static string B64(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s));

    public void Dispose() => _http.Dispose();
}

public sealed class DevicePortalException(HttpStatusCode status, string path, string detail)
    : Exception($"Device Portal returned {(int)status} {status} for {path.Split('?')[0]}. {Trim(detail)}")
{
    public HttpStatusCode Status { get; } = status;
    static string Trim(string s) => s.Length > 300 ? s[..300] : s;
}

public sealed record OsInfo(
    [property: JsonPropertyName("ComputerName")] string ComputerName,
    [property: JsonPropertyName("OsEdition")] string OsEdition,
    [property: JsonPropertyName("OsVersion")] string OsVersion,
    [property: JsonPropertyName("Platform")] string Platform);

public sealed record MachineName([property: JsonPropertyName("ComputerName")] string ComputerName);

public sealed record PackageList([property: JsonPropertyName("InstalledPackages")] List<InstalledPackage> InstalledPackages);

public sealed record InstalledPackage(
    [property: JsonPropertyName("Name")] string Name,
    [property: JsonPropertyName("PackageFamilyName")] string PackageFamilyName,
    [property: JsonPropertyName("PackageFullName")] string PackageFullName,
    [property: JsonPropertyName("PackageRelativeId")] string PackageRelativeId,
    [property: JsonPropertyName("Publisher")] string Publisher,
    [property: JsonPropertyName("IsXAP")] bool IsXap = false)
{
    /// <summary>Name for display. Some system packages report an empty or placeholder Name.</summary>
    public string DisplayName => Name.Trim().Trim('.', '…').Length > 0 ? Name : PackageFamilyName.Split('_')[0];
}

public sealed record InstallState(
    [property: JsonPropertyName("Success")] bool Success,
    [property: JsonPropertyName("Reason")] string? Reason,
    [property: JsonPropertyName("Code")] int Code);

