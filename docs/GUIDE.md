# BackstageLoop 1.1.0 — Complete Guide

Guide for BackstageLoop 1.1.0 · [Download](https://github.com/RedrixTTV/BackstageLoop/releases/latest) · [Website](https://redrixttv.github.io/BackstageLoop/) · [Support the project](https://buymeacoffee.com/redrixgt)

BackstageLoop (formerly called Creative Stage Arc) is a Windows tray app that switches your sound between a headset and a soundbar, or plays on both at once, without opening Windows sound settings. It copies everything playing on the headset to a second playback device with Windows' audio loopback, and gives that device its own volume and equalizer.

## 1. What BackstageLoop is for

Windows sends each app's sound to one output. If you use a headset most of the time but want the soundbar now and then, the usual way is to change the default output in Windows, and then some games and apps keep playing to the old device until they're restarted.

BackstageLoop leaves the headset as the Windows output, so apps never have to move:

```
 Games, browser, calls ──► Headset (Windows output) ──► your ears
                              │
                              └─► BackstageLoop (loopback copy, EQ, volume) ──► Soundbar
```

| Mode | Headset | Soundbar |
| --- | --- | --- |
| **Headset** | Plays as normal | Off (BackstageLoop sends nothing) |
| **Both** | Plays as normal | Plays a copy, with its own EQ and volume |
| **Soundbar** | Muted in Windows | Plays everything |

BackstageLoop only uses documented Windows audio APIs. It doesn't inject into games or apps, never records audio to disk, and sends nothing over the network.

## 2. Installing and first start

| You need | Why |
| --- | --- |
| Windows 10 (2004 / 19041+) or 11, 64-bit | The app is built for it |
| Two playback devices | Your headset (or its DAC) and a soundbar, speakers or any other output |

**Install:** run `BackstageLoop-<version>-Setup.exe` from the [Releases page](https://github.com/RedrixTTV/BackstageLoop/releases/latest). It installs into Program Files (you can pick another folder the first time), with optional desktop and Start menu shortcuts and an option to start when you sign in. Running a newer setup later updates the install in place and keeps your settings.

**Portable:** `BackstageLoop-<version>.exe` runs on its own from anywhere, with no other files. Settings are kept in the same place either way.

**First start:**

1. Keep your headset as the Windows output (Settings → System → Sound → Output).
2. Connect your soundbar or speakers. For a USB soundbar, switch its input to USB.
3. On the **Mirror** page, leave **Listen to** on "Windows default" and check **Send to** shows your soundbar.
4. Pick **Both** or **Soundbar**.

> **HDMI ARC soundbars:** a soundbar's HDMI ARC input expects sound sent back from a TV, which PC graphics cards don't send. Connect it by USB, optical (through a DAC) or analogue instead.

## 3. Window, sidebar and tray

The sidebar has three pages: **Mirror**, **Equalizer** and **Settings**. At the bottom, a dot and label show the current state (orange: playing on the soundbar; yellow: waiting for a device; red: an error), next to the version number.

The **tray icon** (the orange speaker) is the quickest way to switch:

- **Left-click:** open the window.
- **Right-click:** Open BackstageLoop · Headset only · Headset + soundbar · Soundbar only (mute headset) · Exit. The current mode is ticked.

![Tray menu](images/tray.png)

Windows 11 first puts new tray icons in the overflow (^) menu. Drag it onto the taskbar, or turn it on under Settings → Personalisation → Taskbar → Other system tray icons, to keep it visible.

Closing the window keeps BackstageLoop running in the tray (you can turn this off in Settings). To quit, right-click the tray icon → Exit.

## 4. Mirror page

![Mirror page](images/mirror.png)

**Mode switch** (top right): Headset, Both or Soundbar. The card on the left says what's happening, for example "Copying everything playing on Headphones to Speakers (USB Soundbar)".

**Route:**

| Setting | What it does |
| --- | --- |
| **Listen to** | The device to copy: "Windows default" follows whatever Windows is playing to, or pick a specific headset or DAC. |
| **Send to** | The soundbar. "Auto-detect soundbar" finds common soundbars by name (Creative Stage, Sound Blaster Katana, Razer Leviathan, or anything with "soundbar" in its name); otherwise pick it from the list. Any playback device works. |
| **Rescan** | Lists devices again. Usually not needed: Windows tells BackstageLoop when a device is plugged in or removed. |
| **Level meter** | The signal going to the soundbar. |

**Soundbar volume:** a volume slider and mute button for the soundbar copy only. The headset's volume and Windows' volume are not changed.

### Soundbar only

In **Soundbar** mode BackstageLoop mutes the headset in Windows (the same as the mute button in the volume mixer) and the soundbar plays everything. You're never left without sound:

- The headset is unmuted when you switch to Headset or Both, when you exit, and straight away if the soundbar is unplugged or stops working.
- If BackstageLoop ever closes unexpectedly, it unmutes the headset the next time it starts.
- If you had already muted the headset yourself, BackstageLoop leaves it muted and doesn't unmute it later.
- On a few PCs the headset's driver also silences the sound BackstageLoop copies when the headset is muted. If apps are audibly playing to the headset but the soundbar has had only silence for 5 seconds, BackstageLoop switches back to Both and explains why. Turn the headset down with its own volume control instead.

## 5. Equalizer

![Equalizer](images/equalizer.png)

Ten bands from 31 Hz to 16 kHz, ±12 dB each, applied to the soundbar copy only.

- **Presets:** Flat, Bass Boost, Movie, Music, Clear Voice, Gaming, Night. Moving any band shows "Custom".
- **Double-click** a band to put it back to 0 dB. **Reset to flat** clears them all.
- **The switch** at the top turns the whole equalizer off without losing your settings.
- Boosts are balanced automatically (the whole signal is lowered by the largest boost), so loud tracks don't distort. Bands at 0 dB cost nothing.

Your soundbar's own bass and treble settings still apply on top.

## 6. Settings

![Settings](images/settings.png)

| Setting | What it does |
| --- | --- |
| **Start with Windows** | Starts BackstageLoop in the tray when you sign in. |
| **Start minimised to tray** | Skips the window at start; mirroring starts in the background. |
| **Keep running when closed** | The close button hides the window instead of exiting. |
| **Soundbar buffer** | 20–200 ms of extra buffering for the soundbar. Lower keeps it closer to the headset; raise it if you hear crackles (Bluetooth speakers usually need more). |

The **About** card has links to the website, the source code and Buy me a coffee. They open in your browser only when clicked.

## 7. How the audio gets there

1. **Capture:** Windows' WASAPI loopback gives BackstageLoop a digital copy of everything mixed for the headset, before it leaves the PC. The headset itself is not touched.
2. **Process:** the equalizer, the soundbar volume and, if needed, channel mapping (for example 7.1 virtual surround down to a stereo soundbar) and sample-rate conversion.
3. **Play:** the result goes to the soundbar through WASAPI. The headset and soundbar run on separate clocks, so BackstageLoop trims the buffer when it grows, keeping the soundbar from drifting behind.

The soundbar plays a few tens of milliseconds after the headset. You won't notice it when only one is on.

**Idle cost:** in the tray BackstageLoop draws nothing. After a second of silence it stops processing and just sends silence (keeping the timing, so the next sound starts without a click). Devices are only listed when Windows reports a change.

## 8. Upgrading from Creative Stage Arc

BackstageLoop was called Creative Stage Arc up to version 1.3.0. Install BackstageLoop and it:

- removes Creative Stage Arc (its uninstaller runs silently and keeps the settings);
- moves your settings (devices, EQ, volume, output mode, startup options) to `%LocalAppData%\BackstageLoop`;
- keeps start-with-Windows on if it was;
- removes Creative Stage Arc's leftovers: its notification app ID, unpacked files in `%TEMP%\.net\CreativeStageArc`, and the WebView2 cache of very old versions.

Everything moved or removed is listed in `%LocalAppData%\BackstageLoop\migration.log`.

## 9. Files, building and troubleshooting

**Files:** settings in `%LocalAppData%\BackstageLoop\settings.json` (per Windows user and per PC, because device IDs only mean something on one PC).

**Building:** install the .NET 8 SDK and Inno Setup 6 (`winget install Microsoft.DotNet.SDK.8`, `winget install JRSoftware.InnoSetup`), then run `build.bat`. The version lives in `version.txt` (`bump.bat` raises it). GitHub Actions builds every push and attaches the installer, portable exe and source zip to each release.

| Problem | Fix |
| --- | --- |
| "Waiting for your soundbar" | Plug the soundbar in and make sure Windows lists it under Sound → Output. Pick it under **Send to** if it isn't found by name. For a USB soundbar, switch its input to USB. |
| "Windows is already playing straight to the soundbar" | Windows' output is the soundbar itself, so there's nothing to copy. Set the headset as the Windows output, or pick it under **Listen to**. |
| Crackles on the soundbar | Raise the soundbar buffer in Settings (Bluetooth usually needs 100 ms or more). |
| Echo with both on | Lower the soundbar buffer, or use Headset or Soundbar instead of Both. |
| Soundbar only switched back to Both | Your headset's driver silences the copy when muted (see section 4). Use Both and turn the headset down with its own control. |
| The tray icon is missing | Check the overflow (^) menu, and see section 3 to keep it visible. |
| Windows SmartScreen warns on first run | Releases aren't code-signed yet. Choose More info → Run anyway, or build from source. |

BackstageLoop is free software under the [MIT License](https://github.com/RedrixTTV/BackstageLoop/blob/main/LICENSE). Third-party components: [THIRD-PARTY-NOTICES.md](https://github.com/RedrixTTV/BackstageLoop/blob/main/THIRD-PARTY-NOTICES.md).
