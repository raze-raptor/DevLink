# Changelog

All notable changes are documented here. This project follows [Semantic Versioning](https://semver.org) and the [Keep a Changelog](https://keepachangelog.com) format.

## [Unreleased]

## [0.1.0] - 2026-12-06

First public preview.

### Added
- `DevLink.DevicePortal` library: OS info, app list, launch/stop, install/uninstall, restart/shutdown, screenshots, raw requests, CSRF handling, certificate pinning.
- Remote controller input over the Xbox `/ext/remoteinput` WebSocket.
- WPF desktop app: connection dialog with certificate trust, live console view, keyboard and XInput controller forwarding, collapsible app library with search, install from file, full-screen mode, dark theme.
- MCP server (`DevLink.Mcp.exe`) giving AI agents screenshots, controller input, app management, power control and raw Device Portal access.
- DPAPI-encrypted credential storage and a local, redacted log.
- Windows installer (Inno Setup), portable ZIP and SHA-256 checksums.
- Documentation: architecture, protocol notes, extending guide, building, troubleshooting, compatibility, performance.

[Unreleased]: https://github.com/raze-raptor/DevLink/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/raze-raptor/DevLink/releases/tag/v0.1.0
