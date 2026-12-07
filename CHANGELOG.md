# Changelog

BackstageLoop was called Creative Stage Arc up to version 1.3.0. Its version numbers start again from 1.1.0 under the new name; the sections below 1.1.0 are Creative Stage Arc's.

## 1.1.0
- **Renamed from Creative Stage Arc to BackstageLoop.** It started out for the Creative Stage V2, but it works with any soundbar, speakers or audio device Windows can play to, so the name and wording no longer mention one model. The program is now `BackstageLoop.exe`, installed in `Program Files\BackstageLoop`, with settings in `%LocalAppData%\BackstageLoop`.
- Upgrading is automatic: the installer removes Creative Stage Arc (keeping its settings) and keeps start-with-Windows on if it was. On first start, BackstageLoop moves your devices, EQ, volume, output mode and other options over, and removes Creative Stage Arc's leftovers (notification app ID, unpacked files). Each step is listed in `migration.log`.
- **Any soundbar:** "Send to" auto-detects common soundbar names (Creative Stage, Sound Blaster Katana, Razer Leviathan, and any device with "soundbar" in its name), or pick any playback device yourself.
- **Removed: the media player controls** (Now playing, play/pause, previous and next, and Play / Pause in the tray menu). They weren't used. The Mirror page shows a tip about switching outputs from the tray in their place.
- "Soundbar only" safety check: if muting the headset also silences the copy for the soundbar on your PC, BackstageLoop still switches back to Both. It now tells this from each app's own audio level on the headset instead of from the Windows media session, so it also works for games and apps without media controls.
- The portable `BackstageLoop-<version>.exe` needs no files next to it: the icon is built into the exe.
- Settings has an About card with links to the website, the source code and Buy me a coffee.
- If something in the window goes wrong, BackstageLoop writes it to `%LocalAppData%\BackstageLoop\errors.log` and keeps running instead of closing. If it ever does crash in "Soundbar only", it unmutes the headset on the way out.
- New project home: <https://github.com/RedrixTTV/BackstageLoop>, with a website at <https://redrixttv.github.io/BackstageLoop/>. GitHub Actions builds every release (installer, portable exe and source zip), ready for SignPath code signing. MIT licence, with third-party notices.

## 1.2.0 (Creative Stage Arc)
- Native window: the UI is now drawn by WPF instead of a WebView2 (Edge) page. Same layout, pages, colours and controls; no `msedgewebview2.exe` processes and no WebView2 runtime needed.
- Fixed: high Desktop Window Manager (DWM) memory and GPU use while idle. The status dot's endless pulse animation and the 20-per-second level meter kept the web view producing frames all the time, including while minimised. Now nothing animates or redraws in the tray or when minimised, the meter only redraws when the level changes, and the pulse is capped at 30 fps while the window is open.
- Much lower CPU use while idle or while nothing is playing:
  - After 1 second of silence from the headset, the soundbar stream skips the EQ, volume, meter and resampler and just sends silence. It still keeps exactly the same timing, so the next sound starts in sync with no click.
  - EQ bands set to 0 dB are skipped (the Flat preset costs nothing).
  - The level meter is only calculated while the Mirror page is on screen.
  - Playback devices are no longer listed every 2 seconds. Windows now tells the app when a device is plugged in, unplugged or the default output changes, with a safety re-check once a minute.
- The "still running in the tray" hint is a modern Windows toast notification again (with the old balloon only as a fallback).
- The device check now releases its Windows audio objects straight away instead of leaving them for the garbage collector. The tray tooltip is only updated when it changes.
- Settings moved to `%LocalAppData%\CreativeStageArc` (per user, per PC). Settings from 1.0.x and other older locations are moved there automatically, and the old WebView2 cache and other leftovers are removed. See `migration.log` in the same folder.
- Installer: always installs for all users into Program Files. Removes a previous "only for me" install (files, shortcuts, Installed apps entry) and the old web UI files, and points "Start with Windows" at the new exe. A silent uninstall keeps your settings.
- The settings file is written safely (temporary file, then replace), so a crash mid-save can't corrupt it.
- Version is stored once in `version.txt`; `bump-version.bat` raises it (after x.9.0 comes the next major version, e.g. 1.9.0 → 2.0.0).

## 1.0.1 (Creative Stage Arc)
- Fixed: desktop, Start menu and startup shortcuts (and Task Manager) showed a blank icon. The icon file is now in the standard Windows format, and shortcuts use the exe's own icon.
- The installer refreshes Windows' icon cache after installing.
- The version is shown in the sidebar, the title bar, the tray tooltip and Settings.
- Dark tray menu, white speaker icon, Headset / Both / Soundbar output modes.

## 1.0.0 (Creative Stage Arc)
- First release.
