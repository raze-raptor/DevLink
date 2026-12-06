using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DevLink.DevicePortal;

/// <summary>
/// A saved console connection. The password is encrypted with Windows DPAPI (current user scope),
/// so the file is useless on another account or machine. Nothing is ever sent anywhere but the console.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ConsoleProfile
{
    public string Address { get; set; } = "";
    public string Username { get; set; } = "";
    public string ProtectedPassword { get; set; } = "";
    /// <summary>Certificate thumbprint the user explicitly accepted.</summary>
    public string? TrustedThumbprint { get; set; }

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DevLink", "console.json");

    public Uri BaseUri => ParseAddress(Address);

    /// <summary>Accepts "host", "host:port" or a full URL. Default is HTTPS on 11443 (Xbox Device Portal).</summary>
    public static Uri ParseAddress(string address)
    {
        address = address.Trim().TrimEnd('/');
        var b = new UriBuilder(address.Contains("://") ? address : "https://" + address);
        if (!address.Contains("://") && b.Uri.IsDefaultPort) b.Port = 11443;
        b.Path = "/";
        return b.Uri;
    }

    public string GetPassword() => ProtectedPassword.Length == 0 ? "" :
        Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ProtectedPassword), null, DataProtectionScope.CurrentUser));

    public void SetPassword(string pw) =>
        ProtectedPassword = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(pw), null, DataProtectionScope.CurrentUser));

    public DevicePortalClient CreateClient() => new(BaseUri, Username, GetPassword(), TrustedThumbprint);
    public RemoteInput CreateInput() => new(Username, GetPassword(), TrustedThumbprint);

    public static ConsoleProfile? Load(string? path = null)
    {
        path ??= DefaultPath;
        return File.Exists(path) ? JsonSerializer.Deserialize<ConsoleProfile>(File.ReadAllText(path)) : null;
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
