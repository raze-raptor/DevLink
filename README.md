<p align="center">
  <img src="assets/devlink-256.png" width="96" height="96" alt="DevLink icon">
</p>

<h1 align="center">DevLink</h1>

<p align="center">
  A lightweight native remote management and control client for Xbox Developer Mode.
</p>

<p align="center">
  <a href="https://github.com/raze-raptor/DevLink/releases"><img alt="Release" src="https://img.shields.io/github/v/release/raze-raptor/DevLink?include_prereleases&label=release"></a>
  <a href="https://github.com/raze-raptor/DevLink/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/raze-raptor/DevLink/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-blue"></a>
</p>

DevLink connects to an Xbox console in Developer Mode over your local network. You can see the console screen, control it with your keyboard or an Xbox controller plugged into your PC, and launch, stop, install and uninstall apps. No TV or monitor needs to be attached to the console. AI agents can do all of the same things through the built-in [MCP server](docs/MCP.md).

> **AI-generated project**
>
> DevLink was designed and developed primarily using artificial intelligence, including Claude Code and ChatGPT. The repository owner provided the project direction, requirements, feedback and access to physical hardware for testing.
>
> I do not claim to have personally written the original implementation. This project is being released publicly so that experienced developers can review, improve, fork and extend it.
>
> AI-generated code may contain bugs, security vulnerabilities or inefficient implementations. Independent review and community contributions are encouraged.

> **Unofficial project.** DevLink is an independent, community project. It is not affiliated with, endorsed by or supported by Microsoft or Xbox. Xbox is a trademark of the Microsoft group of companies.

<p align="center">
  <img src="docs/images/devlink-home.png" alt="DevLink main window" width="820">
</p>

## Features

| Feature | Status |
|---|---|
| Live console view (screenshot stream, ~35 fps typical) | Tested on hardware |
| Keyboard and Xbox controller input forwarding | Tested on hardware |
| List, launch and stop apps | Tested on hardware |
| Install `.appx` / `.msix` packages, uninstall apps | Implemented, experimental |
| Restart / shut down console | Implemented, experimental |
| MCP server so AI agents can see and control the console | Tested on hardware |
| Saved connection with encrypted password and pinned certificate | Tested |

"Tested on hardware" means checked on an Xbox Series S. See the [compatibility matrix](docs/COMPATIBILITY.md). If you have an Xbox One or Series X, please send a [hardware report](https://github.com/raze-raptor/DevLink/issues/new?template=hardware_report.yml).

## Install

1. Download the latest release from the [Releases page](https://github.com/raze-raptor/DevLink/releases):
   - `DevLink-x.y.z-win-x64-setup.exe`: the installer. It adds a Start Menu entry, can optionally add a desktop shortcut, and uninstalls cleanly. It doesn't need administrator rights.
   - `DevLink-x.y.z-win-x64-portable.zip`: the portable version. Unzip it anywhere and run `DevLink.exe`.
2. Check the download against `SHA256SUMS.txt`, if you like:
   `Get-FileHash .\DevLink-*.exe -Algorithm SHA256`

Requirements: Windows 10 22H2 or Windows 11 (x64). Nothing else needs to be installed, because the .NET runtime is included.

**SmartScreen:** DevLink isn't code-signed yet, so Windows may show "Windows protected your PC". Click **More info**, then **Run anyway**, after confirming the file came from this repository's Releases page and its checksum matches. Don't turn SmartScreen off.

## Connect your console

1. On the Xbox, open **Dev Home** and turn on **Remote Access** (Device Portal). Set a username and password, and note the console's IP address.
2. In DevLink, choose **Connect to a Console** (or press Ctrl+L). Enter the address, username and password.
3. The first time you connect, DevLink shows the console's certificate fingerprint. Trust it only if this is your console. After that, DevLink will refuse to connect if the console presents a different certificate.
4. Open the **Console** tab, click the screen and use these controls:

| Key | Xbox button |
|---|---|
| Enter / Space | A |
| Esc / Backspace | B |
| X, Y | X, Y |
| Arrow keys / WASD | D-pad |
| M / V | Menu / View |
| Q, E (PgUp, PgDn) | LB, RB |
| 1, 3 | LT, RT |
| F11 | Full screen |

If an Xbox controller is connected to your PC, it's forwarded automatically while the Console tab is active. The left stick moves the D-pad.

## Connect an AI agent (MCP)

DevLink includes an MCP server (`DevLink.Mcp.exe`) that gives an agent the same control you have: screenshots, controller input, app management, power, and raw Device Portal requests. It uses the connection you saved in the app, so there's nothing extra to configure. In the app, open **Help → Connect an AI Agent (MCP)** to copy the config. For Claude Code:

```
claude mcp add devlink -- "C:\Users\<you>\AppData\Local\Programs\DevLink\DevLink.Mcp.exe"
```

See [docs/MCP.md](docs/MCP.md) for the tool list and safety notes.

## Privacy and security

- Everything stays on your network. There are no accounts, cloud services, analytics or telemetry.
- The password is stored in `%APPDATA%\DevLink\console.json`, encrypted with Windows DPAPI for your user account. It is sent only to your console.
- The console's self-signed certificate is trusted only after you approve its fingerprint.
- The log at `%LOCALAPPDATA%\DevLink\devlink.log` blanks out IP addresses and credentials, so you can attach it to an issue.
- Don't expose Device Portal (port 11443) to the internet.

See [SECURITY.md](SECURITY.md) to report a vulnerability.

## Build from source

You need Windows 10/11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download). [Inno Setup 6](https://jrsoftware.org/isinfo.php) is only needed to build the installer.

```powershell
git clone https://github.com/raze-raptor/DevLink
cd DevLink
dotnet test                      # unit tests
dotnet run --project src/DevLink.App
.\build.ps1                      # release build, portable zip, installer, checksums -> artifacts\
```

More detail is in [docs/BUILDING.md](docs/BUILDING.md).

## Documentation

- [Architecture](docs/ARCHITECTURE.md): how the code is organised and where to add things
- [Extending DevLink](docs/EXTENDING.md): adding Device Portal features, app UI and MCP tools
- [Device Portal protocol notes](docs/PROTOCOL.md): which endpoints are documented and which were reverse engineered
- [Compatibility matrix](docs/COMPATIBILITY.md)
- [Troubleshooting](docs/TROUBLESHOOTING.md)
- [Performance](docs/PERFORMANCE.md): measured numbers and how to benchmark
- [Contributing](CONTRIBUTING.md) · [Code of Conduct](CODE_OF_CONDUCT.md) · [Changelog](CHANGELOG.md)

## License

[MIT](LICENSE). Third-party components are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
