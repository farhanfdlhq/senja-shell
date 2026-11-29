<p align="center">
  <img src="docs/icon.png" width="96" alt="Senja Shell icon">
</p>

<h1 align="center">Senja Shell</h1>

<p align="center">A macOS-style menu bar, dock, and desktop board for Windows.</p>

<p align="center">
  <a href="https://github.com/farhanfdlhq/senja-shell/releases/latest/download/SenjaShell.exe"><b>⬇ Download for Windows</b></a>
  &nbsp;·&nbsp; 1 file, 270 KB
  &nbsp;·&nbsp; <a href="https://farhanfdlhq.github.io/senja-shell/">Website</a>
</p>

<p align="center"><b>English</b> · <a href="README.id.md">Bahasa Indonesia</a></p>

![Senja Shell, Senja glass theme: menu bar, desktop board with system monitor, sticky notes, calendar and agenda, and the dock](docs/board-senja-en.jpg)

## Features

- **Menu bar**: active app, Wi-Fi, brightness, volume, battery, clock. Scroll over the volume or brightness icon to adjust.
- **Dock**: icons magnify on hover, dots for open apps, auto-hide. Right-click an icon to close an app or End task a hung one.
- **Window previews** when hovering a dock icon.
- **Desktop board**: system monitor, sticky notes, calendar and agenda. Two themes: Senja glass and Cozy.
- **Settings**: dock apps, appearance, board widgets, language, start with Windows.
- **Two languages**: English and Indonesian, picked automatically from your Windows language or region.

The Windows taskbar is hidden while Senja Shell runs and comes back when it quits. Senja Shell also adds a *Senja Shell* folder to the Start menu.

![Cozy theme](docs/board-cozy-en.jpg)

<p align="center">
  <img src="docs/preview-en.jpg" width="640" alt="Window preview when hovering a dock icon">
</p>

![Settings: Settings and Changelog tabs](docs/settings-en.png)

## Install

1. [Download `SenjaShell.exe`](https://github.com/farhanfdlhq/senja-shell/releases/latest/download/SenjaShell.exe) and move it to its own folder, for example `Documents\SenjaShell`. Do not run it from Downloads: other files there could be loaded with it.
2. Run it. If *Windows protected your PC* appears, click **More info** → **Run anyway**.

Made for Windows 11 (Windows 10 version 1903 and later is untested). Senja Shell only goes online when you press *Check for updates*, and sends no personal data.

**Update:** Settings → *About* → *Check for updates* (since v1.1.0). On older versions: *Quit* Senja Shell, replace `SenjaShell.exe` with the new version, then run it.

## Usage

- **Settings:** right-click the logo in the menu bar or the Start button in the dock → *Senja Shell Settings*.
- **Language:** Settings → *General* → *Language*.
- **Quit:** same menu → *Quit*.
- **Emergency:** if the Windows taskbar does not come back, search the Start menu for *Restore Taskbar*.
- **Uninstall:** Settings → *About* → *Uninstall Senja Shell*.

When idle: about 0.02% CPU and 20 MB RAM.

## Limitations

- Primary monitor only.

## Verify your download

`SenjaShell.exe` is not digitally signed yet. Since v1.0.1, release exes are built by GitHub Actions straight from the code in this repo, with a build attestation from GitHub. To check it:

```
gh attestation verify SenjaShell.exe -R farhanfdlhq/senja-shell
```

## License

MIT
