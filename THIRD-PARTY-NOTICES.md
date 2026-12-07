# Third-party notices and credits

BackstageLoop is licensed under the MIT License (see [LICENSE](LICENSE)). It uses the following third-party work, each under its own licence.

## Packages bundled in the built app

| Component | Author | Licence | Used for |
|---|---|---|---|
| .NET 8 runtime, WPF and Windows Forms (self-contained publish) | .NET Foundation and contributors | MIT | Runs the app without a separate .NET install; the window (WPF) and the tray icon and menu (Windows Forms) |
| [NAudio](https://github.com/naudio/NAudio) (NAudio.Wasapi, NAudio.Core) | Mark Heath and contributors | MIT | WASAPI loopback capture and playback, device list and change notifications, device mute, per-app session meters |
| Microsoft.Windows.SDK.NET and WinRT.Runtime (C#/WinRT projection) | Microsoft | MIT | Windows toast notifications |

The licence text of each package ships inside its NuGet package. Every file bundled in BackstageLoop is under an open-source licence; the CI build lists the bundled DLLs and fails if one isn't covered here.

## Not bundled, called at run time

| Component | Notes |
|---|---|
| WASAPI (Windows Audio Session API), Core Audio endpoint volume and session APIs, DWM, toast notifications | Part of Windows. BackstageLoop does not include or redistribute any of these files. |
| Audio drivers | Installed with your audio devices. |

## Platform interfaces

Function signatures of public Windows APIs (DWM window attributes) are declared in BackstageLoop's own code from Microsoft's public documentation, as any program calling those APIs must. No header files or SDK code are included.

## Build tools (not distributed)

| Tool | Licence |
|---|---|
| .NET 8 SDK | MIT |
| Pillow (used by `Assets/make_icon.py` and `tools/write_ico.py` to make the icon) | MIT-CMU (HPND) |
| Inno Setup 6 (Jordan Russell and Martijn Laan) | Inno Setup licence; installers made with it may be distributed freely, including commercially |

## Original work

Everything else in this repository was written for BackstageLoop (named Creative Stage Arc up to version 1.3.0): the C# code, the equalizer filters (using the published formulas of Robert Bristow-Johnson's Audio EQ Cookbook), the theme, the icons and the installer script. No application was decompiled or disassembled to make it. Fonts are the Windows system fonts (Segoe UI Variable, Segoe UI); none are bundled.

## Trademarks

Windows is a trademark of Microsoft. Creative, Sound Blaster and Stage are trademarks of Creative Technology Ltd; Razer and Leviathan of Razer Inc. BackstageLoop is not affiliated with or endorsed by any of them; names are used only to describe compatibility.
