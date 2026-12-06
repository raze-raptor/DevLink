# Contributing to DevLink

Thank you for helping. DevLink is a community project, and reviews, fixes, hardware reports and new features are all welcome.

Please read the [AI authorship note](README.md#devlink) first. Most of the original code was generated with AI tools. Careful review of existing code, especially networking, credential handling and input, is one of the most valuable contributions you can make.

## Ways to help

- **Hardware reports.** Owners of an Xbox One, One X, Series X or any untested console: file a [hardware compatibility report](https://github.com/raze-raptor/DevLink/issues/new?template=hardware_report.yml).
- **Bugs.** Use the bug report template and attach `%LOCALAPPDATA%\DevLink\devlink.log`, which is already redacted.
- **Features.** Open a feature request first for anything large, so we can agree an approach.
- **Good first issues.** Look for the [`good first issue`](https://github.com/raze-raptor/DevLink/labels/good%20first%20issue) label.

## Development

See [docs/BUILDING.md](docs/BUILDING.md) for setup, [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the code layout and [docs/EXTENDING.md](docs/EXTENDING.md) for a worked example of adding a feature.

```powershell
dotnet build
dotnet test
dotnet run --project src/DevLink.App
```

## Pull requests

- Keep each PR focused on one change.
- Add or update unit tests for library changes. `tests/` uses a fake HTTP handler, so no console is needed.
- If you tested on hardware, say which console and OS build. If you didn't, say so; that's fine.
- Document new or reverse-engineered endpoints in [docs/PROTOCOL.md](docs/PROTOCOL.md).
- Update `CHANGELOG.md` under **Unreleased**.
- Never commit IP addresses, credentials, console identifiers or certificate thumbprints. Use `192.0.2.x` (reserved for documentation) in examples.
- If AI tools wrote a substantial part of your change, mention it in the PR. That isn't a problem; it just helps reviewers.

## Style

- Follow the existing formatting (4 spaces, file-scoped namespaces, `var` where the type is obvious).
- Keep code simple: no abstraction until a second implementation needs it.
- UI colours come from the brushes in `src/DevLink.App/App.xaml`.

By contributing, you agree that your contribution is licensed under the [MIT License](LICENSE).
