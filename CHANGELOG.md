# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Windows Update page (and the `updates` command): asks Windows Update, through its official agent interface, which updates are waiting (title, KB number, category, size, driver, restart) and shows the history of installs with their result. Known error codes are explained in plain words, from Microsoft's error code reference; other codes are shown as they are. A failed search does not hide the history. It only reads: nothing is downloaded, installed or hidden, and no other program is started. A button opens the Windows Update page of Settings.
