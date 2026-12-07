# BackstageLoop – switch between your headset and soundbar from the tray

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20me%20a%20coffee-support%20BackstageLoop-FFDD00?logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/redrixgt)
[![Latest release](https://img.shields.io/github/v/release/RedrixTTV/BackstageLoop?label=download)](https://github.com/RedrixTTV/BackstageLoop/releases/latest)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-blue)](LICENSE)

**BackstageLoop** is a free, open-source Windows tray app that lets you **swap between your headset and your soundbar without opening Windows sound settings**. It copies everything playing on your headset to a soundbar (or any other speakers or audio device) with Windows' audio loopback, so one click in the tray gives you **Headset**, **Both** or **Soundbar only**. Games and apps never notice: they keep playing to the same device, and nothing has to be restarted. The soundbar copy gets its own **10-band equalizer** and volume, and your headset's sound is never changed.

![BackstageLoop's Mirror page](docs/images/mirror.png)

**[Download](https://github.com/RedrixTTV/BackstageLoop/releases/latest)** · **[Website](https://redrixttv.github.io/BackstageLoop/)** · **[Full guide](docs/GUIDE.md)** · **[Buy me a coffee](https://buymeacoffee.com/redrixgt)**

## Features

| | |
|---|---|
| **One-click switch** | Headset, Both or Soundbar only, on the Mirror page or from the tray menu |
| **Any audio device** | USB soundbars and speakers, a second DAC, optical, HDMI or monitor audio, Bluetooth: anything Windows can play to |
| **Soundbar only** | Mutes the headset in Windows while the soundbar plays everything, and always gives the sound back when you switch, close the app or unplug the soundbar |
| **Equalizer** | 10 bands (31 Hz–16 kHz, ±12 dB) with presets, for the soundbar only, with automatic headroom so boosts don't clip |
| **Soundbar volume** | Its own volume and mute, separate from the headset |
| **Auto-reconnect** | Picks the stream back up after unplugging, sleep or a change of Windows output |
| **Light on the PC** | Draws nothing in the tray, sends silence without processing when nothing plays, and listens for device changes instead of polling |
| **Tray app** | Starts with Windows, keeps running when closed, single small exe |

## Requirements

- Windows 10 (2004 / 19041 or later) or Windows 11, 64-bit
- Two playback devices: your headset (or its DAC) and a soundbar, speakers or any other output

## Quick start

1. Run `BackstageLoop-<version>-Setup.exe` from the [Releases page](https://github.com/RedrixTTV/BackstageLoop/releases/latest), or use the portable `BackstageLoop-<version>.exe`.
2. Keep your headset as the Windows default output.
3. On the **Mirror** page, leave **Listen to** on "Windows default" and pick your soundbar under **Send to** (common soundbars are found by themselves).
4. Choose **Both** or **Soundbar**. From then on, right-click the tray icon to switch.

## A look around

| Equalizer | Settings |
|---|---|
| ![10-band equalizer with presets](docs/images/equalizer.png) | ![Startup, tray and buffer settings](docs/images/settings.png) |

Every page is explained in the **[guide](docs/GUIDE.md)**.

## Upgrading from Creative Stage Arc

BackstageLoop was called **Creative Stage Arc** up to version 1.3.0. It was made for the Creative Stage V2 soundbar (its HDMI ARC port was the first plan, hence the name), but it works with any audio device, so it was renamed. Run the BackstageLoop installer: it removes Creative Stage Arc, moves your settings over (devices, EQ, volume, output mode), and keeps start-with-Windows on if it was.

## Build from source

1. Install the tools once: `winget install Microsoft.DotNet.SDK.8` and `winget install JRSoftware.InnoSetup`.
2. Double-click `build.bat`. You get `dist\BackstageLoop-<version>.exe` (portable) and `dist\BackstageLoop-<version>-Setup.exe`.
3. The version lives in `version.txt`; `bump.bat` raises it (after x.9 comes the next major version).

GitHub Actions builds the same files on every push, and attaches them to each published release (Releases → Draft a new release, tag `v<version>`). Signing: [SIGNING.md](SIGNING.md) and [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md).

<details>
<summary>Project layout</summary>

```
Audio/AudioMirror.cs       loopback capture -> EQ -> volume -> resample -> soundbar
Audio/Equalizer.cs         10-band peaking EQ, channel mapping, level meter, idle silence
Audio/DeviceService.cs     device list and soundbar auto-detect
Audio/DeviceWatcher.cs     device plug/unplug and default-output notifications
Audio/EndpointMute.cs      headset mute for "Soundbar only"
Audio/SessionActivity.cs   per-app audio levels, for the "Soundbar only" safety check
Shell/                     tray icon and menu, toast notifications, start with Windows, app icon, links
Ui/  Themes/               status dot, slider behaviour, colours and control styles (native WPF)
MainWindow.xaml(.cs)       the window and how it drives the audio engine
AppSettings.cs             settings file
SettingsMigration.cs       moves settings from Creative Stage Arc and older versions, removes leftovers
installer/                 Inno Setup script
docs/                      website (GitHub Pages) and guide
```
</details>

## Files

Settings: `%LocalAppData%\BackstageLoop\settings.json`. Anything moved or removed from older versions is listed in `migration.log` in the same folder.

## Licence and credits

Free software under the [MIT License](LICENSE). Credits and third-party components: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

BackstageLoop is not affiliated with or endorsed by Creative, Razer or any other audio brand. Product names are used only to describe compatibility. Builds aren't code-signed yet, so Windows SmartScreen may warn on first run.

If BackstageLoop is useful to you, you can [buy me a coffee](https://buymeacoffee.com/redrixgt).
