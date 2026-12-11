# Vetrino – Project design

Vetrino puts a Windows PC "under the microscope slide": it examines the machine
precisely, explains what is wrong in plain words, fixes common problems safely
and leaves a report of the work done.

This document is the single source of truth for what Vetrino is, what it must
never do and how it is built. Update it whenever a decision changes.

## Goal

A tool for Windows 10 and 11 that a technician can launch on a customer's PC to
understand in a few minutes what is wrong, fix the common problems safely and
leave a report of the work done.

## Audience

- **Primary**: IT technicians and helpdesk staff (small and medium businesses,
  on-site support).
- **Secondary**: power users who want to understand their own PC.
- **Not for**: people looking for gaming optimizations or aggressive tweaks.

## Features for version 1.0

1. **PC overview**: hardware, Windows, disks, memory, startup, security status.
2. **Event log diagnosis** explained in plain words: BSOD with stop code and
   probable cause, unexpected shutdowns, disk, driver and hardware errors.
3. **Basic repairs**: SFC, DISM, Windows Update reset, network reset, temporary
   file cleanup.
4. **Programs**: list, uninstall and safe removal of leftovers.
5. **HTML report** to attach to a ticket, with what was found and what was done.
6. **Simulation mode and action log** for every action.

Candidates after 1.0: user profiles, printers, Office and Teams, remote
computers, DPC latency. Startup and scheduled tasks were brought forward (decided
on 9 December 2026, after the review of the old WinTechToolkit) and are described below. New features are added one
at a time, only after the 1.0 list is done.

### Basic repairs

Each repair builds an action plan (`src/Core/Repairs`), so it is simulated, confirmed and logged
like every other action. The plan is a list of changes of three new kinds next to the deletions:

- **Run command**: a fixed Windows tool (`sfc.exe`, `dism.exe`, `ipconfig.exe`, `netsh.exe`)
  with fixed arguments, looked up in the Windows system folder only. It is refused
  unless Vetrino runs elevated, and its output is read while it works (SFC writes UTF-16, the others
  the OEM code page). A tool that ends with a code other than its success codes is a failed change.
- After SFC, `SfcChange` reads the `[SR]` lines that SFC wrote in `Windows\Logs\CBS\CBS.log` during
  the run (read-only, without locking the file) and adds to the log which files were repaired and
  which could not be. A log that cannot be read is reported, never a failure of the repair.
- **Rename folder**: only `SoftwareDistribution` and `catroot2` can be renamed, to a `.bak` name.
  Nothing is deleted and the old folder can be put back.
- **Stop service / Start service**: the Windows Update services are changed through the service
  manager (`ServiceController`), not `net.exe`, so "already stopped" and "access denied" are told
  apart. Dependent services are stopped first; a disabled service is never started, only reported.
- **Create restore point**: asks Windows for a System Restore point through its WMI interface
  (`root\default:SystemRestore`), without starting another program, and needs administrator rights.
  Windows allows one point every 24 hours and does not report a skipped request in the return code,
  so the list of points is compared before and after: if no new point appears, the change fails with
  the reason instead of claiming success. It touches no file of the PC.
- Temporary files are removed only through the safe deleter, with a backup, and only entries older
  than one day that are not in use. `Windows\Temp` is cleaned only with administrator rights.
  The folder where .NET unpacks single-file programs (`Temp\.net`) is never touched.

A plan keeps going after a failed step, so that a Windows Update reset always starts the services again.
Known limits: a running command cannot be cancelled yet, and when Vetrino runs under another
administrator account the user Temp folder is that account's, not the logged-on user's.

### Startup and scheduled tasks

`src/Core/Startup` lists and changes what starts with Windows, through the same action plans as
everything else (simulation, confirmation, log). Nothing is ever deleted: an item is only turned off
or back on, so the change can be undone in Vetrino, Task Manager or Task Scheduler.

- **Programs**: the `Run` keys of HKLM (64-bit and `WOW6432Node`) and HKCU, and the user and common
  Startup folders. Turning one off writes only the flag Task Manager keeps in
  `Explorer\StartupApproved\Run`, `Run32` or `StartupFolder` (12 bytes: `02` and zeros for on, `03`
  and the time for off). This layout is not documented by Microsoft: it comes from what Task Manager
  writes and from community sources, so Vetrino only writes over the values it knows (`02`, `03`,
  `06` or no value) and leaves any other value alone, including `08` and `09`, which Task Manager
  shows greyed out.
- **Scheduled tasks**: read and changed through the Task Scheduler interface (`Schedule.Service`).
  Tasks under `\Microsoft` and the task Explorer keeps in the root folder belong to Windows and are
  never listed as changeable. Turning a task off only clears its "enabled" flag.
- **Never changed**: the Windows Security icon (`SecurityHealthSystray.exe`), the tasks of Windows
  and greyed-out items. Items for every user and all tasks need administrator rights. Updaters are
  listed with a note: turning them off stops the security fixes of their program.
- After every change the state is read again; if Windows did not keep it, the change is a failure.

Known limit: when Vetrino runs under another administrator account, the HKCU items and the user
Startup folder shown are that account's, not the logged-on user's.

### Cleanup

`src/Core/Cleanup` measures and frees disk space. Analyze only reads; cleaning goes through an action
plan like everything else (simulation, confirmation, log). Decided with the user on 10 December 2026:
a backup is kept where it makes sense.

- **Temporary files** (user Temp, and `Windows\Temp` with administrator rights): the same rule as the
  temporary files repair (older than one day, not in use, `.net` never touched), through the safe deleter
  with a zip backup. Decided with the user on 11 December 2026: an entry that nothing has created or
  changed for 7 days (`TempRules.NoBackupAge`, checked down to its last file) is deleted without a backup by
  `DeleteOldTempItemChange`, which accepts only entries directly inside a folder named `...Temp` or `...Tmp`
  (a `TEMP` variable pointing elsewhere keeps the backup), checks age and "in use" again right before the
  deletion, and counts as a change that cannot be undone in the confirmation. The temporary files repair
  (`repair temp`) follows the same rule.
- **Windows Update downloads**: the items directly inside `Windows\SoftwareDistribution\Download`, deleted
  without a backup by a dedicated change that accepts nothing else, after stopping `wuauserv` and `bits`;
  only the services that were running are started again. Refused while Windows Update waits for a restart
  (the `RebootRequired` key exists), and without administrator rights.
- **Recycle Bin**: emptied by Windows (`SHEmptyRecycleBin`, size from `SHQueryRecycleBin`), for the current
  user on every drive. Vetrino never opens `$Recycle.Bin`, which stays protected.
- **Old Vetrino backups**: day folders of `Backups` older than 7 days, removed by a change that accepts only
  those folders. There is no backup of a backup, so the page says that those deletions can no longer be undone.

The places removed without a backup start unticked on the page; the temporary files start ticked. Because
temporary files go to a zip first, the page says that their space comes back only when that backup is removed,
and a real cleanup reports how much left the chosen places (measured before and after). The temporary files
repair stays in the console (`repair temp`); in the window the Cleanup page replaces it, and the overview tile
opens that page.

### Programs

`src/Core/Programs` lists the installed programs and removes them, one at a time, through the same
action plans (simulation, confirmation, log). Vetrino never deletes files or keys of a program itself:
the removal is done by the program's own uninstaller, as "Installed apps" does.

- **List**: the `Uninstall` keys of HKLM (64-bit view and `WOW6432Node`) and HKCU. Entries without a
  name or a way to be removed, system components (`SystemComponent = 1`), updates of another program
  (`ParentKeyName`, `ReleaseType` Update, Hotfix, Security Update...) are left out, as Windows does.
  An entry or a key that cannot be read is reported and the others are still listed.
- **Uninstaller**: MSI packages (`WindowsInstaller = 1` or `msiexec` in the command) always run
  `msiexec.exe /x {product code}` from the Windows system folder, whatever their command says. Other
  programs run their `UninstallString` only when it names an `.exe` by full path (scripts, shortcuts
  and relative paths are refused). The uninstaller is started through the shell with its own window,
  so it can still be cancelled there, and put in a job object: Vetrino waits until every process it
  started has ended, because many uninstallers start a copy of themselves and exit at once. The job
  never ends those processes.
- **Result**: the registry decides. Exit code 1602 is "cancelled by the user"; a program still listed
  afterwards is a failure; a program gone with an error code is a success that shows the code; 3010
  and 1641 ask for a restart.
- **Never removed**: Microsoft Edge and its WebView2 runtime, the update health tools, driver packages,
  and programs that ask not to be removed (`NoRemove = 1`). Shared runtimes (Visual C++, .NET, Java,
  DirectX) carry a warning. Programs for every user need administrator rights.

- **Leftovers**: after a removal that succeeded, `ProgramLeftovers` looks at the program's
  `InstallLocation` only. It is offered when it still exists, is one or two levels below Program Files,
  Program Files (x86) or `AppData\Local\Programs` (never the root itself), and no program still
  installed has its install folder or its uninstaller inside, or around, it. The folder is deleted with
  a second plan, through `SafeDeleter` (protected paths refused, zip backup first), after its own
  confirmation. Never in a simulation. Registry keys and `AppData`/`ProgramData` folders are not touched:
  guessing them by name is not safe enough.

- **Window**: the Programs page (`src/App/Views/ProgramsPage`) reads the list when the window opens, filters it by name or publisher and puts an Uninstall button on every program; a button that cannot be used is disabled with its reason in a tooltip. Like Startup, a change runs on a worker thread under `RunningChange`, asks in a dialog and re-reads the list; the leftover folder is a second plan with its own dialog.

Known limits: when the uninstaller is started elevated by Windows itself and Vetrino is not, the job
cannot follow it, so only the first process is waited for.

### Windows Update

A read-only page (`src/Core/Updates`, `updates` command). `WindowsUpdateSource` talks to the Windows Update Agent
(`Microsoft.Update.Session`, the interface Microsoft documents for this) through the same late-bound COM helper as the
Task Scheduler code, and uses only read members: search for updates that are not installed and not hidden, query the
history, ask whether a restart is pending. Nothing is downloaded, installed, hidden or changed, and no other program is
started, so it needs no simulation, confirmation or log. `UpdateCollector` reads each part on its own, so a search that
fails (no network, a blocked service) still shows the history. `UpdateErrors` explains only the error codes that
Microsoft documents (Windows Update error codes reference); an unknown code is shown as it is. Installing or hiding
updates is not offered: it would need the safety layer and is left for a later, separate decision.

## What Vetrino must never do

- Change the system without explicit confirmation and without first showing the
  list of what will change.
- Delete files or registry keys without a backup, or outside a single controlled
  place with protected paths.
- Apply performance or privacy tweaks, disable Windows protections or perform
  aggressive "debloat".
- Send data off the PC (no telemetry), or download and run code from the
  internet without verification.
- Freeze the window during a long operation.
- Do anything other than what the button says.

## Safety principles

- **Simulation first**: every action that changes the system supports a
  simulation mode that lists what would be touched without touching it.
- **Confirmation with a list**: before a change the user sees exactly what will
  be modified and confirms it.
- **Backups**: registry keys are exported to `.reg` and files and folders are
  saved in a `.zip` before they are deleted. If the backup fails, nothing is
  deleted.
- **Centralized deletion**: one component deletes files and keys, with protected
  paths (system folders, user profiles, personal folders, Vetrino's own folder).
  No direct deletion anywhere else in the code.
- **Action log**: every action, simulated or real, is recorded and ends up in
  the report.
- **Logged-on user session**: actions that concern the user run in the session
  of the logged-on user, even when Vetrino runs under another admin account.
- **Background work**: long operations run in the background with progress; the
  window never freezes.

### How the safety code is organized

All of it lives in `src/Core/Safety`:

- Every change to the system is an `IChange`. Changes are grouped in an
  `ActionPlan` and only `ActionRunner` runs them: it simulates or asks for
  confirmation through `IConfirmationPrompt`, checks each change again right
  before it runs and writes every outcome to the action log.
- `SafeDeleter` is the only code that deletes files, folders and registry keys.
  `ProtectedPaths` and `ProtectedRegistryKeys` decide what may be deleted
  (32-bit registry views are checked as the keys they mirror, and the user
  profiles are also read from the registry). A whole user profile is protected
  apart from the content of `AppData\Local`, `AppData\Roaming` and
  `AppData\LocalLow`; the Microsoft registry keys are protected apart from
  uninstall entries and App Paths. `BackupStore` names the backups.
- A folder is deleted item by item from the list that went into its backup:
  anything added or changed after the backup stays where it is. Paths reached
  through a folder link (junction or symbolic link) or on a network drive are
  refused, because the protection compares names, not where a link leads.
- A change whose check throws is blocked with the reason; the other changes of
  the plan still run.
- The log (`Logging/JsonLinesActionLog`) is append-only, one JSON Lines file per
  day in `Logs`; backups go to `Backups`. Both folders are protected.
- The data folder (`SafetyServices.DefaultDataDirectory`) is `%ProgramData%\Vetrino`
  when Vetrino runs as administrator, so every administrator account of the PC
  shares one history and one set of backups, and `%LOCALAPPDATA%\Vetrino`
  otherwise. Every user may create folders in ProgramData, so
  `SharedDataFolder` creates it with access for Administrators and SYSTEM only
  (owner Administrators, nothing inherited) and uses it only when it is a real
  folder (not a link), owned by Administrators, SYSTEM or TrustedInstaller, that
  nobody else may change; otherwise the account's folder is used. Settings
  (theme) and reports always stay in the account's folder.

### How the event log diagnosis is organized

All of it lives in `src/Core/Events` and only reads:

- `IEventSource` supplies warnings, errors and critical events. The Windows
  implementation reads the System and Application logs with a filtered query,
  newest first, at most 20,000 events per log, and never writes or clears them.
- `EventRules` maps a provider and an event id to a topic (blue screen,
  unexpected shutdown, disk, hardware, driver, graphics, service, program, update).
  `StopCodes` holds the common blue screen codes with a name and a probable cause.
  Stop codes and program names are taken from the event text with language
  independent patterns; when the text cannot be read the provider and id are shown.
- `EventAnalyzer` groups the events into findings and lists errors that no rule
  explains but that appear at least three times as recurring (known noise such as
  DCOM 10016 is ignored). It is pure, so it is tested with fake events.
- `EventsViewBuilder` produces the same sections and rows as the overview, so the
  window, the console and the HTML report show the same text from `.resx`.
- A log that cannot be read is reported as a problem and the other log is still used.

## Technical choices

- **Language and UI**: C# with WPF on **.NET 10** (LTS, supported until
  November 2028). Move to .NET 12 (LTS) when it ships.
- **Distribution**: a single **self-contained, compressed `.exe`** for win-x64.
  Nothing has to be installed on the customer's PC. No self-update, no
  `irm | iex`, no scripts embedded in a launcher: one clear, verifiable
  download, published with its SHA-256.
- **Console use**: the same logic is available from the command line through
  the `Cli` project.
- **Windows commands**: .NET APIs first, external processes (SFC, DISM) where
  needed, PowerShell only for rare cases.
- **Tests**: xUnit, written together with every feature, with dedicated tests
  for the safety components.
- **Code signing**: planned from the start. A new SignPath Foundation request
  once the project has some public visibility; a paid certificate otherwise.

### Languages

- The user interface ships in **English only** for now, because the tool is
  meant to be universal.
- It is built from day one for **many languages**: every user-facing string
  lives in standard `.resx` resource files under a **stable key**
  (for example `Events.Title`), never with the English text as the key.
  Adding a language means adding one `Strings.<culture>.resx` file, with no
  code changes.
- The HTML report uses the same resources, so it follows the chosen language.

### Repository layout

| Path | Content |
| --- | --- |
| `src/Core` | All logic (diagnosis, repairs, safe deletion, report), no UI |
| `src/App` | WPF user interface, one page per section |
| `src/Cli` | Command-line version on top of `Core` |
| `tests/Core.Tests` | xUnit tests for `Core`, especially the safety components |
| `docs/` | Design document, user guide |

### Code rules

- One file, one responsibility; keep files under 300–400 lines.
- Plain UTF-8, no special encoding rules.
- Nullable reference types on, warnings treated as errors.
- Code, comments and commit messages in English.

## How we work

- **GitHub is the only copy** of the project. There is no local working copy.
- **Build and tests run on GitHub Actions** (`windows-latest`) on every push and
  pull request. Each run publishes the `.exe` as a downloadable artifact, so the
  app can be tried without downloading the source.
- **Branches**: daily work goes to `dev` in small commits, one topic each.
  At every milestone a pull request from `dev` to `main` is opened and merged
  after the maintainer's review. Tags and releases are published only after the
  maintainer's explicit approval.
- **Small, frequent releases**: each release adds one complete, tested piece.
- **Done means tested on a real Windows PC**, not only in CI.
- **Other projects**: Vetrino is MIT licensed. Other tools may inspire ideas,
  never code (several are GPL-3).

## Roadmap

1. Project design document (this file).
2. Repository skeleton: .NET solution with `Core`, `App`, `Cli`, tests; CI build
   and tests on every push; README and CHANGELOG.
3. Safety foundations, before any feature: simulation, confirmations, action
   log, safe deletion with protected paths and backups, with tests.
4. First feature: PC overview and HTML report.
5. **Release 0.1**: published by GitHub Actions with the `.exe` and its SHA-256,
   tested on a real PC (done: v0.1.0, 9 December 2026).
6. Next features one at a time: event log diagnosis (done, with its own page in
   the window), basic repairs and restore point (done), activity page (done),
   startup items and scheduled tasks (done), programs (list, uninstall and install-folder leftovers, with a page in the window and a console command).
7. Visibility and signing: README with screenshots and a short video, winget,
   then code signing.
