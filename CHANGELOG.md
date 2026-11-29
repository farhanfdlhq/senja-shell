# Changelog

**English** · [Bahasa Indonesia](CHANGELOG.id.md)

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [SemVer](https://semver.org/).

## [1.1.0] - 2026-11-30

### Added
- Two interface languages: Indonesian and English. Automatic by default: Indonesian when the Windows display language or region is Indonesia, otherwise English. Change it in Settings → General → Language.
- Start menu shortcuts are renamed to match the language.
- Update from Settings → About → **Check for updates**. The new exe is used only if its SHA-256 matches the GitHub release, its version matches the tag, and its self-test passes. Senja Shell connects to the internet only when you press this button.

## [1.0.1] - 2026-11-30

### Changed
- Release exes are built by GitHub Actions from the code in the repo and come with a GitHub build attestation.

### Fixed
- When Quick Settings (Wi-Fi, volume) or the notification panel is open, clicking an app in the dock now closes the panel and opens that app. Before, the click did nothing until you closed the panel yourself.

## [1.0.0] - 2026-11-29

First stable release.

### Added
- Screen brightness in the menu bar (laptops): hover the sun icon and scroll.
- Settings is split into three tabs: Settings, About, and Changelog.
- The changelog is shown as a timeline with a dot and line per version.

### Changed
- On/off options in Settings use switches instead of checkboxes. Board theme and widgets dim when the board is off.
- Volume and brightness: the percentage shows right away and updates while you scroll; touchpads adjust more smoothly.

### Fixed
- Bold text in the changelog no longer shows asterisks.
- Opening Settings while its window is already open (for example minimized) now brings it to the front; before, nothing happened.
- Buttons react only when the mouse is pressed and released on the same button. Before, dragging from elsewhere and releasing over a delete button (dock list in Settings, sticky note) or close button (window preview) triggered it.
- Dock apps whose exe no longer exists (for example after uninstalling) no longer show as an invisible empty slot: they show a letter tile, and clicking offers to remove them from the dock.
- Buttons and tabs in Settings show a focus ring when selected with the Tab key.
- Dock prompts (Force quit / End task, app not found) always appear in front. Before, they could open behind other windows and stay hidden, since the taskbar is hidden.
- Start menu shortcuts (Settings, Restore Taskbar) and autostart are refreshed at startup when they still point to an exe in an old location, for example after updating into another folder.
- Previews of apps with many windows no longer cover the dock: thumbnails shrink and columns are added until they fit.
- Tooltips (for example "Start" in the dock) no longer pop up on their own after Win+D.

## [0.5.1] - 2026-11-29

### Fixed
- Icons of apps whose exe only has a small icon (for example Laragon) no longer show small inside a box in the dock and Settings.

## [0.5.0] - 2026-11-29

### Added
- **Uninstall Senja Shell** button in Settings (About): quits Senja Shell, restores the Windows taskbar, and removes autostart, the Start menu shortcuts, and `SenjaShell.exe`. Notes, agenda, and settings can be kept or deleted.

### Fixed
- Apps without an installer that are registered by their exe path (for example Laragon) now appear in the "Add app" list.

## [0.4.0] - 2026-11-29

Results of a security, bug, and performance audit.

### Added
- Input limits: sticky notes up to 120 characters and 12 notes, agenda 80 characters, app search 40 characters.
- Start menu > Senja Shell: "Senja Shell Settings" (searchable in Windows Search) and "Restore Taskbar" shortcuts.
- Single-file release: `SenjaShell.exe` contains everything, including emergency taskbar recovery (`--restore-taskbar`), so `Pulihkan-Taskbar.cmd` is no longer needed.
- README: download button, install/uninstall steps, pictures of the Senja glass and Cozy board themes.

### Fixed
- End task can no longer kill Explorer after Windows reuses a process ID (PID); the End task check reads the process without a cache.
- The dock shrinks automatically when there are too many apps for the screen width.
- App names containing `|` no longer break the dock list; duplicate lines in pins.txt are ignored.
- The Settings window no longer freezes while loading the app list.
- The dock no longer stutters when pins.txt changes.

### Security
- Board data files over 1 MB are set aside, not loaded.

### Removed
- Unused code (about 30 lines).

## [0.3.0] - 2026-11-29

Back to a performance focus: the desktop board is trimmed to three widgets.

### Added
- Senja-themed right-click menus (dark, rounded corners) replace the default white Windows menus.
- Settings can be opened by right-clicking the Start button (Windows logo) in the dock.
- Right-click a sticky note: change color (6 colors), cut/copy/paste, delete note. Other text boxes also use the themed edit menu.
- Sticky note font follows the theme: Segoe UI for Senja glass, handwriting (Segoe Print) for Cozy.
- Force quit (End task) in the dock icon right-click menu, with confirmation. Hung apps are marked "not responding". The Windows shell and system processes cannot be force quit from the dock.

### Removed
- Board widgets: clock, to-do, focus timer and its notifications, daily progress, journal, desktop files panel, app shortcuts, and the sunset window illustration.

### Fixed
- The agenda box hint no longer overflows; the month title no longer overlaps the arrow buttons; system monitor percentages no longer touch the bars.

### Changed
- The desktop board now holds the system monitor, sticky notes, and calendar with agenda. The monitor updates every 2 seconds and only while the board is visible.
- Existing journal and focus statistics stay in `board.json` so they are not lost.

## [0.2.0] - 2026-11-29

### Added
- A full-screen desktop board replaces the dashboard: to-do, sticky notes, calendar with agenda (type `09:00 meeting` for a timed item), 25/5/15-minute focus timer with notifications, daily progress, journal, desktop files panel, clock, system monitor, shortcuts.
- Two board themes: Senja glass (wallpaper + glass cards) and Cozy (pegboard, paper cards, sunset window illustration). Each widget can be turned on or off in Settings.
- Board data is saved in `%APPDATA%\SenjaShell\board.json` with a backup file; a damaged file is never overwritten.
- Version number and history in Settings → About; the version also appears in the menu bar right-click menu.

### Security
- App IDs and browser profile names from other windows are filtered before being used as arguments.
- Window titles are no longer written to the log.

## [0.1.0] - 2026-11-29

First beta, tested on Windows 11 25H2.

### Added
- Menu bar at the top of the screen: active app name, Wi-Fi, volume, battery, clock. Reserves screen space like the taskbar.
- Dock: icons magnify on hover, dots for open apps, auto-hide, separate icons per Chrome/Edge profile.
- Window previews when hovering a dock icon (DWM, including minimized windows).
- Desktop dashboard: clock, CPU, RAM, battery, SSD, shortcuts. Appears instantly on `Win + D`.
- Senja-themed Settings window.
- The initial dock list is taken from the Windows taskbar pins.
- `--self-test` for a quick check.
