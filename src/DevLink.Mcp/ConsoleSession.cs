using DevLink.DevicePortal;

namespace DevLink.Mcp;

/// <summary>Lazily opened, shared connection to the console for all tool calls.</summary>
public sealed class ConsoleSession : IAsyncDisposable
{
    readonly SemaphoreSlim _lock = new(1, 1);
    ConsoleProfile? _profile;
    DevicePortalClient? _client;
    RemoteInput? _input;

    ConsoleProfile Profile => _profile ??= ConsoleProfile.Load(Environment.GetEnvironmentVariable("DEVLINK_PROFILE"))
        ?? throw new ModelContextProtocol.McpException(
            "No console is configured. Open the DevLink app and use File > Connect to Console once; the MCP server reuses that connection.");

    public DevicePortalClient Client => _client ??= Profile.CreateClient();

    public async Task<RemoteInput> InputAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            if (_input is { IsConnected: true }) return _input;
            if (_input != null) await _input.DisposeAsync();
            _input = Profile.CreateInput();
            await _input.ConnectAsync(Profile.BaseUri, ct);
            return _input;
        }
        finally { _lock.Release(); }
    }

    public async Task<InstalledPackage> FindAppAsync(string query, CancellationToken ct)
    {
        var apps = await Client.GetInstalledPackagesAsync(ct);
        var hit = apps.FirstOrDefault(a => a.PackageFullName.Equals(query, StringComparison.OrdinalIgnoreCase))
               ?? apps.FirstOrDefault(a => a.PackageFamilyName.Equals(query, StringComparison.OrdinalIgnoreCase))
               ?? apps.FirstOrDefault(a => a.DisplayName.Equals(query, StringComparison.OrdinalIgnoreCase));
        if (hit != null) return hit;
        var partial = apps.Where(a => a.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
                                   || a.PackageFullName.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        return partial.Count switch
        {
            1 => partial[0],
            0 => throw new ModelContextProtocol.McpException($"No installed app matches '{query}'. Call list_apps."),
            _ => throw new ModelContextProtocol.McpException($"'{query}' matches several apps: {string.Join(", ", partial.Select(p => p.DisplayName))}. Use the full package name."),
        };
    }

    public async ValueTask DisposeAsync()
    {
        if (_input != null) await _input.DisposeAsync();
        _client?.Dispose();
    }
}
