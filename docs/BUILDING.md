# Building DevLink

## Requirements

- Windows 10 22H2 or Windows 11, x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php), only for the installer: `winget install JRSoftware.InnoSetup`

Visual Studio is optional. Any editor plus the `dotnet` CLI is enough.

## Common tasks

```powershell
dotnet build                                   # everything, Debug
dotnet test                                    # unit tests (no console needed)
dotnet run --project src/DevLink.App           # run the desktop app
dotnet run --project src/DevLink.Mcp           # run the MCP server on stdio
.\build.ps1                                    # Release: tests, publish, zip, installer, SHA256SUMS.txt
.\build.ps1 -SkipInstaller                     # without Inno Setup
```

Output goes to `artifacts\`:

| File | Contents |
|---|---|
| `DevLink\` | Self-contained app folder (`DevLink.exe`, `DevLink.Mcp.exe`, runtime) |
| `DevLink-<ver>-win-x64-portable.zip` | That folder, zipped |
| `DevLink-<ver>-win-x64-setup.exe` | Installer |
| `SHA256SUMS.txt` | Checksums |

## Testing against a real console

`tools/DevLink.Probe` runs read-only checks and benchmarks against a console:

```powershell
dotnet run --project tools/DevLink.Probe -- setup     # one-time: address, credentials, certificate
dotnet run --project tools/DevLink.Probe              # info, app list, screenshot and input-socket timings
dotnet run --project tools/DevLink.Probe -- latency   # presses D-pad Down/Up and times the visible change
```

It shares the saved connection with the app (`%APPDATA%\DevLink\console.json`).

## Versioning and releases

The version lives in `Directory.Build.props` and follows [Semantic Versioning](https://semver.org).

To release:
1. Update the version and `CHANGELOG.md`.
2. Commit, then tag and push: `git tag v0.2.0 && git push origin v0.2.0`.
3. The release workflow builds, tests and packages, then publishes a GitHub Release with the installer, the zip and checksums. Versions below 1.0.0, and tags with a suffix such as `-beta`, are marked as pre-releases.

## Regenerating the icon

`assets/devlink.svg` is the source design. `tools/make-icon.ps1` renders `assets/devlink.ico` (16–256 px) and `assets/devlink-256.png` from the same geometry, using thicker strokes at small sizes.
