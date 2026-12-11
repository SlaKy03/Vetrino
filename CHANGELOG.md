# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Battery health in the Overview and in the HTML report: original capacity, capacity when full today, health (share of the original capacity), charge level, power status and charge cycles, plus the maker and type of the battery when it reports them. A tile with the health and the charge appears on the dashboard. Read-only, with the battery driver of Windows (no command is run, nothing is changed). A PC without a battery, such as a desktop, shows no tile and one line saying so. Values the battery does not report are left out.
- User profiles: a "User profiles" page in the window and a `profiles` console command list the Windows profiles of the PC with the account, the folder, its size, when it was last used and a status (you, signed in now, folder not found, temporary profile left by Windows, account not found by Windows). The list is read from the registry and the account names are translated by Windows itself; no command is run and no credential is read. The folders are measured without following folder links, so a link is never counted twice; without administrator rights the folders of other users cannot be opened in full and their size is shown as "at least". Profiles of Windows services are not listed.
- Deleting user profiles: select profiles on the User profiles page ("Select unused for 180 days" picks the ones nobody has signed in to) and delete them, or run `profiles delete <id>... [--apply]`. Windows itself removes the folder and the registry entries together (the function System Properties uses), so nothing is left half-deleted. Only the profile is deleted, never the account (a domain account lives on the domain controller). There is no backup, and the confirmation says so. The profile of the user running Vetrino, users who are signed in, Windows service profiles, the accounts Windows creates itself (Administrator, Guest, DefaultAccount, WDAGUtilityAccount, DefaultUser, DefaultUser0), temporary profile entries and folders that are not directly inside the profiles folder are refused, checked again right before each deletion, and Windows is asked afterwards that the profile is really gone. Needs administrator rights, simulated by default, confirmed and logged.
- Repairing user profiles: for a user who gets a temporary profile at sign-in ("We can't sign in to your account"), select the line marked "Temporary profile left by Windows" on the User profiles page and press "Repair selected", or run `profiles repair <id> [--apply]`. It does what Microsoft documents: the temporary entry of Windows' profile list is removed, the `.bak` entry takes its name back and its State is set to 0. Both entries are saved as `.reg` files in Vetrino's backups first, and no profile folder is touched. Refused while the user is signed in, when the profile folder is gone, has no settings file (`NTUSER.DAT`) or is not directly inside the profiles folder, when the account has another profile that is not a temporary one (an old `.bak` entry next to the profile the user works in today is left alone), and without administrator rights; afterwards Windows' list is read again to check the entry is back. Simulated by default, confirmed and logged.
- Windows Update page (and the `updates` command): asks Windows Update, through its official agent interface, which updates are waiting (title, KB number, category, size, driver, restart) and shows the history of installs with their result. Known error codes are explained in plain words, from Microsoft's error code reference; other codes are shown as they are. A failed search does not hide the history. It only reads: nothing is downloaded, installed or hidden, and no other program is started. A button opens the Windows Update page of Settings.
- Printers page and `printers` command: the printers of the PC with their status and the documents waiting for each, a button to clear one queue or all of them, and a button to restart the print spooler. The list is read with the Windows printing API, the spooler is only stopped and started through the service manager, and every action goes through the simulation, the confirmation list and the activity log. Clearing a queue and restarting the spooler need administrator rights; the documents removed from a queue are not recoverable.
- Event log: what to do about the problems found. The steps are in the order to try them (restore point first, then DISM before System File Checker, then the more invasive ones). The steps Vetrino can do have a tick box, ticked by default; "Run selected" runs the ticked ones in order on the Repairs page, each with its own confirmation, and stops at the first one that is declined or fails. "Copy for a ticket" copies the problem or the problems and the steps as plain text. The texts follow Microsoft's guidance and are general suggestions, not a diagnosis.
- An icon for Vetrino: a microscope on a Mauve tile (a *vetrino* is a microscope slide), drawn for this project. It is the icon of `Vetrino.exe` and `vetrino-cli.exe` in Explorer, and of the window in the taskbar and in Alt+Tab, in seven sizes from 16 to 256 px (the three smallest have a simpler drawing so they stay readable). The vector sources are in `assets/`, with a script to rebuild the `.ico` file; the title bar shows the logo, drawn as a vector image, next to the name.
- Event log: the card next to the table now opens on a summary, "All problems in the table", so nothing has to be selected first. It lists the steps for every line shown, each step once, in one order: back up, restore point, the hardware checks (power and heat, new hardware, drive, memory), the quick fixes for one service, program or driver, then the Windows repairs (DISM before System File Checker, then the Windows Update reset) and the Windows updates last. The same tick boxes and "Run selected" work on the summary, and "Copy for a ticket" copies every line of the table followed by the steps. A filter or the search box changes the summary with the table. Selecting a line shows the card of that problem as before, with an "All problems" button to come back to the summary.
- When Vetrino runs as another account than the one signed in to Windows (an administrator account typed in when Windows asked), the status bar says so in the warning colour, for example "Running as CONTOSO\helpdesk-admin, signed in: CONTOSO\anna", and its tooltip explains that the Temp folder, the startup items and programs for one user, the Recycle Bin and Vetrino's activity log and backups are those of the administrator account. The names are read from Windows (the account of the process and the user of its session); nothing is changed.
- Event log in three tabs: "Problems" (the filters and the table), "Solutions" (the steps for every line of the table, each step once, in one order: back up, restore point, the hardware checks (power and heat, new hardware, drive, memory), the quick fixes for one service, program or driver, then the Windows repairs (DISM before System File Checker, then the Windows Update reset) and the Windows updates last) and "Details" (the selected line: what the problem is, how often and when, the likely cause and what it means). The first line of the table is selected when the page opens, and the selection stays when the filter or the search box changes the table. The tab names show how many problems and steps there are. The tick boxes and "Run selected" are in the Solutions tab and keep their state while you read the other tabs; "Copy for a ticket" copies every line of the table followed by the steps (Solutions) or the selected problem with its steps (Details). A filter or the search box changes the Solutions tab with the table.

### Changed

- HTML report redesigned: a header with the computer and what it is, a list of what needs attention, the dashboard tiles as cards (a grid that always fills its rows), a heading and a table per section (disks and volumes with a usage bar, startup items, repeated errors, what was done), one block per network adapter, and short sections two by two. It follows the light or dark setting of the system and has a Light / dark switch in the page that needs no script; printed, it is always on white and rows do not split across pages. Still one file with no script and nothing loaded from outside, and every status is also written in words, not only coloured.
- Confirmation: a change that keeps no backup (deleting a user profile, clearing a print queue, emptying the Recycle Bin) is now told apart from the ones that can be undone. The window shows a warning in words above the list, marks those lines "cannot be undone", and "Make the changes" stays off until the box "I understand that these changes cannot be undone" is ticked. The console prints the same warning before it asks to type `yes`.

- Event log page reworked for daily use: one filter button per kind of problem found (with the number of events) instead of nine tiles, the kinds with nothing found in one line, buttons that open Event Viewer, Reliability Monitor and the minidump folder. The "Likely cause" column moved into the Details tab.
- Overview: Network comes right after Windows; Startup moves to the end.
- Title bar redrawn: one bar of the same height and colour across the window (the colour of the sidebar and the status bar), the name and version always visible, also with the menu collapsed. The version is shown as "v0.2.0"; a label such as "dev" appears next to it only on builds that are not a final release. Simulation is a clearer switch with its state written out ("On" or "Off"). The window buttons are taller and wider, with a hover and a pressed look in both themes (red when closing) and a tooltip.
- Overview, Network: one block for each adapter, with its name and IPv4 address in the header, the model and the MAC address in a quiet line below, and the gateway, DNS servers, DHCP and link speed in equal columns, instead of one long list where the adapters ran into each other. The connection the PC reaches the network through is first, outlined and marked "Main connection" (when there is more than one adapter); other cards follow; virtual adapters (VMware, VirtualBox, Hyper-V and WSL, container and VPN adapters) are folded under "Virtual adapters (n)" and open with a click. Adapters are recognised as virtual by their name and by the address ranges VMware, VirtualBox, Hyper-V and Parallels use, and only the grouping depends on it: no address is hidden. The Network tile of the dashboard follows the same choice of main connection, so a VPN or a virtual switch listed first no longer takes its place. The console command keeps its flat list.

### Fixed

- "Restart as administrator" keeps the simulation switch and the open page. Before, the new window opened with the simulation off and on the Overview, so the next click after the Windows prompt was a real change.
- Cleanup: "Open the backup folder" starts File Explorer by its full path in the Windows folder. Started by name alone, a file called `explorer.exe` next to Vetrino (in the Downloads folder, on a USB stick) would have been started in its place.
- User profiles: the profiles of single services and application pools (the accounts a database engine or a web server runs under) are no longer listed as people, so they cannot be selected or deleted. Only local, domain and Microsoft Entra ID accounts are listed; every other kind of profile counts as a Windows service profile.
- An error nobody expected no longer closes the window without a word: it is shown, the details are saved as a text file in `%LOCALAPPDATA%\Vetrino\Logs`, and the window stays open so a change that is running can finish and reach the log.
- Only one Vetrino window opens per Windows session, so two windows cannot make changes at the same time. "Restart as administrator" still works: the new copy waits a few seconds for the old one to close.
- Restarting the print spooler, the Windows Update reset and the cleanup of update downloads start again the services that depend on the ones they stop. Windows stops those together with the service, and starting the service alone left them off until the next restart of the PC (a print accounting service that depends on the spooler, for example). Only the ones that were running are started.
- A plan that stops services starts them again even when the run is cut short because the activity log cannot be written (a full disk). Before, the Windows Update services or the print spooler could be left stopped.
- Windows Update reset: when a service cannot be stopped, the folders are not renamed and the other services are not stopped; the services are still started again.
- Printers: the page no longer hangs when a shared printer's print server is down. The list is read from the PC's own printer list first, then each printer is asked on its own with a limit of 5 seconds; a printer that does not answer stays in the list as "Not responding", and its queue is not cleared blindly. A list that changes while it is read (a document arrives) is read again instead of being reported as unreadable.
- Repairs: a repair that runs a Windows tool can now be stopped. While System File Checker, DISM or a network command runs, a "Stop" button sits next to its output; after a confirmation the tool is ended together with what it started, the steps after it are not started, and the result and the log say so. A tool that never ends is ended on its own: after 5 minutes for the quick ones (`ipconfig`, `netsh`), after 4 hours for System File Checker and DISM. In the console, Ctrl+C does the same instead of leaving the tool running alone, and a tool still running when Windows shuts down is ended with Vetrino.
- Deletion: Vetrino started from the root of a drive (a USB stick, `C:\`) no longer treats the whole drive as its own folder, which made it refuse every deletion there; only its own file is protected.
- Deletion also protects the shared .NET runtime, `Common Files\microsoft shared` and `Common Files\System`, the installer cache in `ProgramData\Package Cache`, and the folders of a Windows upgrade (`$Windows.~BT`, `$Windows.~WS`, `Windows.old`).
- Printers: clearing the queue of a printer shared by a print server (`\\server\printer`) now warns, before the confirmation, that the documents of the other users waiting in that queue are removed too.
- Deletion: a path on a drive made with `subst` is checked under the name of the folder it stands for, so `S:\System32` is recognised as `C:\Windows\System32` and refused; a subst drive for a network share is refused. The Windows Update download cache is only accepted in the real Windows folder, not in another folder with the same name. The `.reg` backup of a registry key is now really ended after 2 minutes (before, the limit could not be reached).
- Repairs: "Reset network" first saves a copy of the network settings (addresses, gateway, DNS servers and whether they come from DHCP, for every connected adapter) as a text file among Vetrino's backups, so settings typed by hand can be put back after the reset. The confirmation names the adapters with settings typed by hand. When the settings cannot be read or the file cannot be written, nothing is reset. The settings are read with .NET's network classes; no command is run for it.
- Programs: an uninstall no longer waits forever when the uninstaller leaves a browser open at the end (a survey page): once the program has left the list of installed programs, nothing more is waited for. An uninstaller that hands the work to a copy of itself which escapes the watch is no longer reported as "still installed" too early: the list is asked again every 2 seconds for up to a minute first.
- Programs: after an uninstall, a leftover folder is no longer offered when something still uses it: a running program started from it, a Windows service whose program is in it, or a startup item that points into it. A folder right below Program Files (such as a maker's folder) is also kept when another product of the same maker is installed and does not say where it lives. These are read only (process list, the services' registry entries, the startup items); nothing else changes.

## [0.2.0] - 2026-12-11

### Changed

- Backups: the Cleanup page has a card about Vetrino's own backups: what they take, how much of it is older than the chosen days, an "Open folder" button, and the days after which the backups are offered for removal (3, 7 or 30; 7 by default), saved in `backup-days.txt` in Vetrino's data folder. Nothing is removed on its own: the old backups are still removed from the "Old Vetrino backups" row, with confirmation. A warning appears when the backups take 2 GB or more. The backups stay in `%LOCALAPPDATA%\Vetrino\Backups`, so they are not synced by OneDrive and are not left in a shared place.
- Overview: the Startup tile is replaced by two tiles, Network (IPv4 address of the adapter that reaches the network, with the adapter name and the gateway) and Restart (whether Windows is waiting for a restart). The detailed list gets a Network section (adapter, IPv4 address, gateway, DNS servers, MAC address, DHCP, link speed; no IPv6, no public address, read with .NET) and a "Restart pending" row in the Windows section, in the window and in the HTML report.
- Cleanup page: after a cleanup the page shows a summary (space removed, skipped and failed changes, or what a simulation would do) with an "Open in Activity" button, instead of a list of every file; the activity log keeps the full list.
- Caution is shown in orange instead of yellow, easier to tell from green. Programs mark each risk level with its own shape (dot, triangle, cross) as well as its colour.

### Fixed

- Safe deletion deletes exactly what went into the backup: a file added to a folder after its backup, or changed since, is left in place, and an incomplete backup `.zip` is removed.
- Deletion refuses paths reached through a folder link (junction or symbolic link) and paths on network drives.
- Boot, recovery and paging items at the root of a drive (`Boot`, `EFI`, `Recovery`, `bootmgr`, `pagefile.sys`...), registry hive files (`NTUSER.DAT`, `UsrClass.dat`) and every profile registered in Windows are protected, also when Vetrino runs as SYSTEM.
- 32-bit registry views (`WOW6432Node`) are protected like the keys they mirror.
- A change whose check fails (for example access denied) is blocked with the reason instead of stopping the whole run, and a log that cannot be written no longer records an applied change a second time as failed.
- The action log can be read while a run writes to it, and its file names no longer depend on the calendar of the system language.
- Temporary file cleanup keeps a folder when anything inside it is new or open, and uses the creation time as well, so files a setup has just unpacked are kept.
- Repair tools start in their own folder instead of the folder Vetrino was started from.
- Overview: a firewall profile turned off or on by Group Policy is shown as such; the private profile is called "Private"; a WMI query that hangs stops after 30 seconds; one unreadable drive no longer hides the others.
- Window: status, progress and error texts are announced by screen readers, buttons and sidebar entries show a visible keyboard focus on both themes, and the status marks on the cards have a spoken name.
- The theme choice is saved in the data folder even when the profile has no local application data folder.
- Release workflow: the tag name is read from the environment instead of being pasted into the script.
- Windows Update reset: the services are stopped and started through the service manager instead of `net.exe`, whose exit code was the same for "already stopped" and "access denied", so a refused service is now reported as failed and a disabled service is not started.
- DISM: exit code 3010 (done, restart needed) is a success that says to restart, not a failure.
- Deletion protects the whole user profile apart from program data in `AppData\Local`, `AppData\Roaming` and `AppData\LocalLow`, and the Microsoft registry keys apart from uninstall entries and App Paths.

### Added

- Activity page: filters for the part of Vetrino a run came from (Cleanup, Repairs, Startup, Programs), "Only problems" (changes that failed or were refused) and a search in files, commands and errors. Changing the period reads the log again by itself.
- Startup page: a Note column marks updaters, items Windows protects and items that cannot be changed, with the full note as a tooltip.
- Cleanup: a Cleanup page in the window and a `cleanup` console command measure, then free, the space taken by temporary files (yours, and `Windows\Temp` with administrator rights), the Windows Update downloads, the Recycle Bin and Vetrino's own backups older than 7 days. Temporary files are saved in a backup first; the other places are removed without one, each by a change that accepts only that place, and start unticked. The update services are stopped meanwhile and started again only if they were running, and the downloads are left alone while Windows waits for a restart to finish installing updates. Simulated by default, confirmed and logged.
- Startup page: the items are a table with a filter and one button that turns the selected item off or on.
- Repairs page: the repairs are a compact list with the buttons on the right, and the page scrolls to the progress when a repair starts. Temporary files are cleaned from the Cleanup page, which the "Free up space" tile of the overview opens; the console keeps `repair temp`.

- Installed programs: a Programs page in the window (list read when the window opens, filter by name or publisher, an Uninstall button per program with the same simulation, confirmation and log, and the folder a program left behind offered afterwards) and a `programs` console command list the programs Windows shows in "Installed apps" (the Uninstall keys for every user, 64-bit and 32-bit, and for the current user), with version, publisher, install date, size and an id, and removes one with its own uninstaller, as Windows does. MSI packages are always removed with `msiexec.exe /x` from the Windows folder; other uninstallers must be an `.exe` and open their own window, where the uninstall can still be cancelled. Vetrino waits for the copies many uninstallers start of themselves, then reads the registry again: a program that is still listed is never reported as removed. Microsoft Edge, its WebView2 runtime, the update health tools, driver packages and programs that ask not to be removed are never removed; shared runtimes (Visual C++, .NET, Java) carry a warning; programs for every user need administrator rights. One program at a time, simulated by default, confirmed and logged. After a real removal, the install folder the uninstaller left behind is offered for deletion (only a program folder inside Program Files or `AppData\Local\Programs` that no other installed program uses), with its own confirmation, through safe deletion with a zip backup.
- Startup and scheduled tasks: a Startup page in the window and a `startup` console command list the programs that start with Windows (Run keys and Startup folders) and the scheduled tasks that are not part of Windows, and turn them off or back on. Nothing is deleted: programs use the same on/off flag as Task Manager, tasks their own "enabled" flag, so the change can be undone here, in Task Manager or in Task Scheduler. Windows Security, the tasks of Windows and items Task Manager shows greyed out are never changed; items for every user and tasks need administrator rights; updaters carry a note that turning them off stops their security fixes. Every change is simulated or confirmed, logged, and read back to check that Windows kept it.
- Restore point: a repair that asks Windows for a System Restore point before the others (`repair restore`, and a card in the window). It checks that Windows really created the point, because Windows silently skips a second one within 24 hours.
- The system file check (SFC) now ends with a summary read from `CBS.log`: which corrupted files were repaired and which could not be (the log is only read, and an unreadable log never fails the repair).
- Basic repairs, each one planned, simulated, confirmed and logged through the safety foundations:
  - system file check (SFC) and component store repair (DISM: check, scan, restore);
  - Windows Update reset (stops the update services, renames `SoftwareDistribution` and `catroot2` to `.bak`, starts the services);
  - DNS cache clear and network reset (DNS, Winsock, TCP/IP);
  - cleanup of temporary files older than one day, through safe deletion with a backup.
- `repair` command in the console, and a Repairs page in the window with a confirmation dialog, live output and a button to restart as administrator.
- The HTML report lists what was done: the repairs of the session from the window, or `report --actions <n>` from the console (read from the action log).
- Quick actions on the overview page (restore point, clean temporary files, check system files): they open the Repairs page and show the full list of changes for confirmation before anything runs.
- Activity page in the window: everything Vetrino did in the last 7, 30 or 90 days (repairs and deletions, simulated or real), newest first, read from the action log.
- Event log page in the window, using the same diagnosis as the command line, with a choice of period (7, 30 or 90 days).
- Light and dark themes (Catppuccin Latte and Mocha, with a few colors darkened for contrast): follows the Windows setting by default, with a manual choice in the sidebar that is remembered.
- Sidebar navigation between pages; results are kept when switching.

## [0.1.0] - 2026-12-09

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
- PC overview (read-only): computer, Windows, hardware, memory, disks, startup
  items and security status (antivirus, firewall, UAC, Secure Boot, TPM,
  BitLocker). A section that cannot be read is reported and the rest still works.
- Window with an "Examine this PC" button that runs in the background and a
  "Save HTML report" button.
- HTML report to attach to a ticket: a single file with its style inside, no
  scripts and nothing loaded from the internet, with a list of items to check.
- Command-line `overview` and `report [--output <file>] [--force]` commands.
- GitHub Actions build on Windows: build, tests and a single self-contained
  `Vetrino.exe` with its SHA-256 as a downloadable artifact.
- Event log diagnosis (read-only): reads the warnings, errors and critical events
  of the System and Application logs and explains them in plain words:
  blue screens with stop code, name and probable cause, unexpected shutdowns,
  disk and file system errors, hardware (WHEA), driver, graphics and Windows
  Update failures, failed services and crashing programs. Errors with no known
  explanation that appear at least three times are listed as recurring.
- Command-line `events [--days <n>]` command; the HTML report now includes the
  diagnosis (`--days <n>` sets the period, `--no-events` leaves it out).
