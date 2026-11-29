# Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

> Status: application submitted to SignPath Foundation, not yet approved. Releases up to and including v1.0.0 are unsigned.

## Team roles

- Committers and reviewers: [farhanfdlhq](https://github.com/farhanfdlhq)
- Approvers: [farhanfdlhq](https://github.com/farhanfdlhq)

## Build

Every release binary is built from this repository by GitHub Actions ([`.github/workflows/build.yml`](.github/workflows/build.yml)), using only `build.cmd` and the C# compiler that ships with Windows. Each signing request is approved manually.

## Privacy policy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

## Changes to the system

- Hides the Windows taskbar while running and restores it on exit. If it does not come back, run *Pulihkan Taskbar* from the Start menu.
- Creates a Start menu folder *Senja Shell* with two shortcuts.
- Adds a startup shortcut only when the user turns on *Jalankan Senja Shell saat Windows mulai*.
- Stores its data in `%APPDATA%\SenjaShell`.

Uninstall: Settings → *Tentang* → *Uninstall Senja Shell* removes all of the above.
