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
- GitHub Actions build on Windows: build, tests and a single self-contained
  `Vetrino.exe` with its SHA-256 as a downloadable artifact.
