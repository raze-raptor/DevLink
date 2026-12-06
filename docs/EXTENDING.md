# Extending DevLink

Most new features need three small changes: a library method, a UI entry and an MCP tool. Here's a complete example that adds "list running processes".

## 1. Library: wrap the endpoint

`src/DevLink.DevicePortal/DevicePortalClient.cs`:

```csharp
public sealed record ProcessInfo(
    [property: JsonPropertyName("ImageName")] string ImageName,
    [property: JsonPropertyName("ProcessId")] int ProcessId,
    [property: JsonPropertyName("WorkingSetSize")] long WorkingSetSize);

public sealed record ProcessList([property: JsonPropertyName("Processes")] List<ProcessInfo> Processes);

public async Task<IReadOnlyList<ProcessInfo>> GetProcessesAsync(CancellationToken ct = default) =>
    (await GetJsonAsync<ProcessList>("api/resourcemanager/processes", ct)).Processes;
```

`GetJsonAsync`, `SendAsync` and `SendRawAsync` handle authentication, CSRF, certificate pinning and errors, so a new endpoint usually needs only one line.

Add a test in `tests/DevLink.DevicePortal.Tests` using the `FakeHandler` pattern already there. Tests check the request (method, path, query) and the JSON parsing without needing a console.

## 2. MCP: expose it to agents

`src/DevLink.Mcp/ConsoleTools.cs`. Tools are discovered automatically:

```csharp
[McpServerTool(Name = "list_processes", ReadOnly = true), Description("Running processes with memory use.")]
public async Task<IReadOnlyList<ProcessInfo>> ListProcesses(CancellationToken ct = default) =>
    await s.Client.GetProcessesAsync(ct);
```

Mark tools that change state with `Destructive = true`, so MCP clients can ask the user before running them. Throw `ModelContextProtocol.McpException` with a helpful message for user errors, because agents see that text.

## 3. App: add UI

For a one-off action, add a `MenuItem` in `MainWindow.xaml` and a handler that calls `Run("Doing X", () => _client!.DoXAsync())`. `Run` handles the status bar, the error dialog and logging.

For a new view, add a `TabItem` to `Tabs` in `MainWindow.xaml`. Keep colours to the brushes in `App.xaml` so themes stay consistent.

## Guidelines

- Keep protocol code in `DevLink.DevicePortal`. The app and MCP server should only call it.
- Put Xbox-only (`ext/...`) or reverse-engineered behaviour in its own method, and document it in [PROTOCOL.md](PROTOCOL.md) with what you tested it on.
- Don't log credentials or addresses. `Log.Write` redacts IPv4 addresses and Basic auth, but don't rely on that alone.
- Only add an abstraction once there's a second implementation that needs it.
