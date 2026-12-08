# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Project design document (`docs/PROJECT.md`).
- .NET 10 solution with `Core`, `App` (WPF), `Cli` and xUnit test projects.
- Localized text through `.resx` resources with stable keys (English).
- Command-line `help` and `version` commands.
- Safety foundations, used by every future action that changes the system:
  - simulation mode that lists what would change without touching anything;
  - confirmation that shows the full list of changes, including the items that
    will be skipped and why;
  - action log in `%LOCALAPPDATA%\Vetrino\Logs`, one JSON Lines file per day,
    with every simulated and real change;
  - safe deletion in a single place, with protected folders and registry keys,
    a `.zip` backup of files and folders and a `.reg` backup of registry keys in
    `%LOCALAPPDATA%\Vetrino\Backups`. If the backup fails, nothing is deleted.
- Command-line `delete` command to try safe deletion: simulation by default,
  `--apply` asks to type `yes` before changing anything.
- GitHub Actions build on Windows: build, tests and a single self-contained
  `Vetrino.exe` with its SHA-256 as a downloadable artifact.
