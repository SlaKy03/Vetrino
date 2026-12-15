<p align="center">
  <img src="assets/vetrino.svg" alt="The Vetrino icon: a microscope" width="112">
</p>

# Vetrino

[![Build](https://github.com/SlaKy03/Vetrino/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/SlaKy03/Vetrino/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Put a Windows PC under the microscope.**

Vetrino is a tool for Windows 10 and 11 that a technician can launch on a
customer's PC to understand in a few minutes what is wrong, fix common problems
safely and leave a report of the work done.

> **Status:** early development. [Release 0.1.0](https://github.com/SlaKy03/Vetrino/releases/tag/v0.1.0)
> brought the PC overview with an HTML report.
> [Release 0.2.0](https://github.com/SlaKy03/Vetrino/releases/tag/v0.2.0)
> adds the event log diagnosis, the basic repairs, startup items, installed programs, cleanup,
> an activity log with filters and a network section in the overview.

## Why Vetrino

A first look at a PC that "does not work" usually means a dozen windows and
commands: Event Viewer, Task Manager, Disk Management, the startup list, the
installed programs, `sfc`, `dism`, a restore point first, then a note for the ticket.
Vetrino puts that routine in one window:

- **One view of the PC**: hardware, disks, network, startup, security status and
  battery, with what looks wrong listed first.
- **The event log in plain words**: repeated errors grouped, with the likely cause and
  the repairs to try, in the right order.
- **Repairs that explain themselves**: each one says what it will change, can be
  simulated first, asks for confirmation and is written to a log.
- **Nothing to install and nothing sent anywhere**: a single `.exe` you can run from
  a USB stick, with no telemetry and no network code of its own.
- **A report for the ticket**: one HTML file, readable without Vetrino.

It is built for technicians who work on other people's PCs, so it is careful by
default: protected folders are never touched, deletions are backed up first (apart from old temporary files) and can be
restored, and it never disables Windows protections.

## Screenshots

Every page in the light and the dark theme; click a picture to see it full size. They show made-up data, not a real PC.

<table>
  <tr>
    <td align="center" width="50%">
      <a href="docs/images/overview-light.png"><img alt="Overview, light theme" src="docs/images/overview-light.png" width="420"></a>
      <br><sub><b>Overview</b> · light</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/images/overview-dark.png"><img alt="Overview, dark theme" src="docs/images/overview-dark.png" width="420"></a>
      <br><sub><b>Overview</b> · dark</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <a href="docs/images/events-light.png"><img alt="Event log, light theme" src="docs/images/events-light.png" width="420"></a>
      <br><sub><b>Event log</b> · light</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/images/events-dark.png"><img alt="Event log, dark theme" src="docs/images/events-dark.png" width="420"></a>
      <br><sub><b>Event log</b> · dark</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <a href="docs/images/repairs-light.png"><img alt="Repairs, light theme" src="docs/images/repairs-light.png" width="420"></a>
      <br><sub><b>Repairs</b> · light</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/images/repairs-dark.png"><img alt="Repairs, dark theme" src="docs/images/repairs-dark.png" width="420"></a>
      <br><sub><b>Repairs</b> · dark</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <a href="docs/images/cleanup-light.png"><img alt="Cleanup, light theme" src="docs/images/cleanup-light.png" width="420"></a>
      <br><sub><b>Cleanup</b> · light</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/images/cleanup-dark.png"><img alt="Cleanup, dark theme" src="docs/images/cleanup-dark.png" width="420"></a>
      <br><sub><b>Cleanup</b> · dark</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <a href="docs/images/startup-light.png"><img alt="Startup, light theme" src="docs/images/startup-light.png" width="420"></a>
      <br><sub><b>Startup</b> · light</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/images/startup-dark.png"><img alt="Startup, dark theme" src="docs/images/startup-dark.png" width="420"></a>
      <br><sub><b>Startup</b> · dark</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <a href="docs/images/programs-light.png"><img alt="Programs, light theme" src="docs/images/programs-light.png" width="420"></a>
      <br><sub><b>Programs</b> · light</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/images/programs-dark.png"><img alt="Programs, dark theme" src="docs/images/programs-dark.png" width="420"></a>
      <br><sub><b>Programs</b> · dark</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <a href="docs/images/activity-light.png"><img alt="Activity, light theme" src="docs/images/activity-light.png" width="420"></a>
      <br><sub><b>Activity</b> · light</sub>
    </td>
    <td align="center" width="50%">
      <a href="docs/images/activity-dark.png"><img alt="Activity, dark theme" src="docs/images/activity-dark.png" width="420"></a>
      <br><sub><b>Activity</b> · dark</sub>
    </td>
  </tr>
</table>

## Planned for 1.0

- **PC overview**: hardware, Windows, disks, memory, startup, security status.
- **Event log diagnosis** in plain words: BSOD stop codes and probable causes,
  unexpected shutdowns, disk, driver and hardware errors.
- **Basic repairs**: SFC, DISM, Windows Update reset, network reset, temporary
  file cleanup.
- **Startup and scheduled tasks**: turn programs that start with Windows and
  scheduled tasks that are not part of Windows off and back on, deleting nothing.
- **Programs**: list, uninstall and safe removal of leftovers (page in the window and `programs` command).
- **Cleanup**: measure, then free space in temporary files, Windows Update downloads,
  the Recycle Bin and old Vetrino backups (page in the window and `cleanup` command).
- **Printers**: see the printers and their queues, clear a stuck queue, restart the print spooler (page in the window and `printers` command).
- **HTML report** to attach to a ticket.
- **Simulation mode and action log** for every action.

## Safe by design

- Nothing changes without your confirmation and a list of what will change.
- Every change can be simulated first.
- Files and registry keys are backed up before deletion; protected paths are never touched.
- Every action, simulated or real, is written to a log.
- No telemetry: nothing leaves the PC.
- No performance tweaks, no "debloat", no disabled protections.

## Download

Vetrino is a single `.exe`: nothing to install. Releases are on the
[Releases page](https://github.com/SlaKy03/Vetrino/releases), each with its
SHA-256. The latest development build is available as an artifact of the
[Build workflow](https://github.com/SlaKy03/Vetrino/actions/workflows/build.yml).

The `.exe` is not signed yet, so Windows SmartScreen may show "Windows protected
your PC" the first time it runs: choose **More info**, then **Run anyway**.
Before running it on a customer's PC, check that the file is the published one.
In PowerShell, in the folder of the download:

```powershell
(Get-FileHash .\Vetrino.exe -Algorithm SHA256).Hash
```

The result must be the value in the `Vetrino.exe.sha256` file of the same release.

## Privacy

Vetrino has no telemetry, no account and no update check, and its own code opens
no network connection: what it reads from the PC stays on the PC. The HTML report
is a single file that loads nothing from outside. Two functions use the network
only because Windows does it for the component they start: the Windows Update page
asks the update service configured on the PC (Microsoft, or the organization's
WSUS) which updates are pending, and the component store repair runs
`dism /RestoreHealth`, which may download files from Windows Update.

## Removing Vetrino

There is nothing to uninstall: delete `Vetrino.exe`. Vetrino creates no startup
entry, service or registry value of its own. What it leaves behind are folders:
the activity log and the backups in `%LOCALAPPDATA%\Vetrino` (in
`%ProgramData%\Vetrino` for the runs as administrator) and the HTML reports in
`%LOCALAPPDATA%\Vetrino\Reports`. Delete them to remove everything. A restore
point made before a repair is a normal Windows restore point: remove it from
System Protection (`SystemPropertiesProtection`).

## Command line

The same logic is available from the console:

```text
vetrino-cli help
vetrino-cli version
vetrino-cli overview
vetrino-cli events [--days <n>]
vetrino-cli repair [<name> [--apply]]
vetrino-cli startup [disable|enable <id>... [--apply]]
vetrino-cli programs [uninstall <id> [--apply]]
vetrino-cli cleanup [<area>... [--apply]]
vetrino-cli printers [clear <name>... | --all | restart] [--apply]
vetrino-cli report [--output <file>] [--force] [--days <n>] [--no-events] [--actions <n>]
vetrino-cli delete <file, folder or registry key>... [--apply]
```

`events` and `overview` only read: nothing on the PC is changed. `events` reads
the System and Application event logs of the last 30 days (or `--days`) and
explains blue screens, unexpected shutdowns, disk, driver, graphics and hardware
errors, crashing programs and failed services, plus errors that keep coming back.
`report` includes the same diagnosis unless `--no-events` is given.

`delete` only shows what would change. With `--apply` it lists the changes,
asks you to type `yes`, saves a backup (`.zip` for files and folders, `.reg`
for registry keys) and then deletes exactly what the backup holds. Protected
locations, such as Windows, Program Files itself, user profiles (apart from
program data in `AppData`), boot and recovery files, registry hives and the
Microsoft registry keys (apart from uninstall entries), are always skipped, and
so are paths reached through a folder link or on a network drive.
`restore` lists what was deleted with a backup in the last 30 days, numbered, and
`restore <number>... --apply` puts it back where it was (nothing is ever overwritten); the
Activity page does the same with "Restore deleted items…".
Every action is recorded in `%LOCALAPPDATA%\Vetrino\Logs`, or in
`%ProgramData%\Vetrino\Logs` when Vetrino runs as administrator (see below).

`repair` lists the basic repairs: `restore` (create a System Restore point), `sfc`, `dism`, `update` (reset Windows Update),
`dns`, `network` (DNS, Winsock and TCP/IP reset) and `temp` (old temporary files).
Like `delete`, it only shows what would run unless `--apply` is given, and then asks
you to type `yes`. The commands need a console run as administrator, and their output
is shown while they work. `report --actions <n>` adds what was done in the last `n`
days (repairs and deletions, from the action log) to the HTML report.

`startup` lists the programs that start with Windows and the scheduled tasks that
are not part of Windows, each with an id such as `run:HKCU:OneDrive` or
`task:\Vendor\Updater`. `startup disable <id>...` turns them off and `startup enable <id>...`
turns them back on, without deleting anything: programs get the same on/off flag Task
Manager uses, tasks their "enabled" flag. Windows Security, the tasks of Windows and
items Task Manager shows greyed out are never changed. Without `--apply` it only shows
what would change; items for every user and scheduled tasks need a console run as
administrator.

`cleanup` measures the space that can be freed: `temp` (your temporary files older than a
day and not in use), `wintemp` (the same in `Windows\Temp`), `updates` (the Windows Update
downloads), `bin` (the Recycle Bin) and `backups` (Vetrino's own backups older than 7 days).
`cleanup <area>...` cleans them (`all` = every area that can be cleaned now). Temporary files
that nothing has touched for 7 days are deleted without a backup; newer ones are saved in a
backup first, like every deletion. The other areas are removed for good,
because a copy would take the space it frees: Windows downloads updates again when it needs
them, the Recycle Bin is emptied by Windows itself, and an old backup has no backup. The
update services are stopped while the downloads are removed and started again only if they
were running, and nothing is done while Windows waits for a restart to finish installing
updates. `wintemp` and `updates` need a console run as administrator.

`programs` lists the installed programs as "Installed apps" shows them, each with an id
such as `HKLM:{GUID}`, `HKLM32:Tool` or `HKCU:Tool`. `programs uninstall <id>` removes one
program with its own uninstaller, which opens its own window: MSI packages always go through
`msiexec.exe /x`, and Vetrino checks afterwards that the program is really gone. Microsoft
Edge and WebView2, the update health tools, driver packages and programs that ask not to be
removed are never removed. Without `--apply` it only shows what would run; programs for every
user need a console run as administrator. After a real removal, if the install folder is still there, Vetrino shows it and asks again before deleting it (with a backup); a folder that another program uses is never offered.

## Building from source

Requirements: the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
on Windows.

```text
dotnet build Vetrino.slnx
dotnet test --solution Vetrino.slnx
dotnet publish src/App/Vetrino.App.csproj -c Release -r win-x64 -o publish
```

## Project layout

| Path | Content |
| --- | --- |
| `src/Core` | All logic, no user interface |
| `src/App` | WPF user interface |
| `src/Cli` | Command-line version |
| `tests/` | xUnit tests |
| `docs/` | [Project design](docs/PROJECT.md) |

## Translations

The interface is in English for now. Every string lives in
`src/Core/Resources/Strings.resx` under a stable key, so a new language only
needs a `Strings.<culture>.resx` file.

## License

[MIT](LICENSE)
