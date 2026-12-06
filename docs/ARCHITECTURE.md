# Architecture

DevLink is deliberately small. There are three shipping projects and one developer tool:

```
src/
  DevLink.DevicePortal/   Reusable client library (net10.0, no UI)
    DevicePortalClient.cs   REST API: system info, apps, install, power, screenshots, raw requests
    RemoteInput.cs          Controller input over the /ext/remoteinput WebSocket
    ConsoleProfile.cs       Saved connection: address, user, DPAPI-encrypted password, trusted cert
  DevLink.App/            WPF desktop app (DevLink.exe)
    MainWindow.*            Shell: menu, toolbar, library, tabs, status bar
    ConnectDialog.*         Connection and certificate trust
    Rendering/FramePump.cs  Screenshot stream -> live view
    Input/InputRouter.cs    Keyboard + XInput gamepad -> RemoteInput
    Log.cs                  Local, redacted diagnostics log
    App.xaml                Theme (all colours in one place)
  DevLink.Mcp/            MCP server for AI agents (DevLink.Mcp.exe, stdio)
    ConsoleTools.cs         One method per tool
    ConsoleSession.cs       Shared lazy connection
tests/DevLink.DevicePortal.Tests/   Unit tests against a fake HTTP handler
tools/DevLink.Probe/                Hardware check and benchmarks (developer use)
tools/make-icon.ps1                 Regenerates assets/devlink.ico from vector geometry
installer/DevLink.iss               Inno Setup script
build.ps1                           Test, publish, package, checksum
```

## Boundaries

| Concern | Lives in | Depends on |
|---|---|---|
| Networking, authentication, protocol | `DevLink.DevicePortal` | .NET only |
| Remote input protocol | `DevLink.DevicePortal/RemoteInput.cs` | .NET only |
| Credential storage | `ConsoleProfile` (Windows DPAPI) | Windows |
| Rendering | `DevLink.App/Rendering` | WPF |
| Local input capture | `DevLink.App/Input` | WPF, XInput |
| UI | `DevLink.App` | all of the above |
| Agent access | `DevLink.Mcp` | library + MCP SDK |

The library knows nothing about the UI or MCP. A fork can build a CLI, a different UI framework or an automation service on top of `DevLink.DevicePortal` alone.

All Xbox-specific behaviour is in two places: the `ext/...` endpoints in `DevicePortalClient` (`ext/screenshot`) and `RemoteInput` (`ext/remoteinput`). Everything else is standard Windows Device Portal.

## Key decisions

- **No MVVM framework, no DI container in the app.** The UI is one window with code-behind. It's small enough to read in one sitting, so a framework would add more indirection than it saves. The MCP server uses the generic host only because the MCP SDK expects it.
- **Screenshot streaming instead of video.** The console doesn't expose a video stream through Device Portal. `FramePump` keeps up to 4 screenshot requests in flight (the console sometimes stalls one for about 250 ms). It decodes on a background thread at the size the frame is displayed, reuses one pixel buffer, and writes into a single `WriteableBitmap`. Streaming stops whenever the Console tab isn't visible. See [PERFORMANCE.md](PERFORMANCE.md).
- **Trust on first use for certificates.** The console's certificate is self-signed. The user confirms its SHA-1 thumbprint once and it is pinned. Other certificates are rejected unless they chain to a trusted root.
- **Folder publish, self-contained.** `DevLink.exe` and `DevLink.Mcp.exe` share one copy of the .NET runtime, and ReadyToRun speeds up startup.

## Data locations

| What | Where |
|---|---|
| Saved console connection | `%APPDATA%\DevLink\console.json` (password DPAPI-encrypted, current user) |
| Log | `%LOCALAPPDATA%\DevLink\devlink.log` (IPs and credentials redacted, 1 MB rotation) |

Nothing is written anywhere else, and nothing leaves the machine except requests to the console.
