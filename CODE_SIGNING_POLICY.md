# Code signing policy

> BackstageLoop is applying to the SignPath Foundation open-source programme. Releases are unsigned until it is accepted.

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

## What is signed

Only files built by this repository's GitHub Actions workflow (`.github/workflows/build.yml`) from the public source in [RedrixTTV/BackstageLoop](https://github.com/RedrixTTV/BackstageLoop):

- `BackstageLoop.exe` (released as the portable `BackstageLoop-<version>.exe`, and installed by the installer)
- `BackstageLoop-<version>-Setup.exe`

Every signing request is approved by hand. Nothing built elsewhere, and no third-party file, is signed with the project's certificate.

## Team roles

| Role | Members |
|---|---|
| Committers and reviewers | [RedrixTTV](https://github.com/RedrixTTV) |
| Approvers (approve each signing request) | [RedrixTTV](https://github.com/RedrixTTV) |

All members use multi-factor authentication on GitHub and SignPath.

## Privacy

BackstageLoop does not send any information to any networked system. It talks only to Windows and the audio devices on your own PC. Settings and its migration log stay in `%LocalAppData%\BackstageLoop`. The links on the Settings page (website, source code, Buy me a coffee) open a web page in your browser only when you click them.

## What BackstageLoop changes on your system

BackstageLoop runs as a normal user, without administrator rights. While the soundbar is on (Both or Soundbar), it records the playback device you choose with Windows' audio loopback and plays a copy, with your equalizer and volume, on the device you choose. Audio is never written to disk.

- **Headset mute:** in "Soundbar only" it mutes the headset device in Windows, exactly as the volume mixer's mute button does. It unmutes it when you switch back, when the soundbar disconnects, when it closes, or on its next start if it closed unexpectedly. A headset you had muted yourself is left alone.
- **Registry (current user):** the optional "Start with Windows" value under `Software\Microsoft\Windows\CurrentVersion\Run`, and an app ID under `Software\Classes\AppUserModelId\BackstageLoop` so Windows shows its notifications. Turning start-with-Windows off removes that value.
- **Earlier name:** on its first start it moves settings left by Creative Stage Arc (this app's name up to 1.3.0) into its own folder, and removes that version's leftovers: its notification app ID, start-with-Windows value, WebView2 cache and the files .NET unpacked to `%TEMP%\.net\CreativeStageArc`. Each step is written to `migration.log`.
- **Installer:** installs to Program Files with an uninstaller, optional shortcuts and the optional sign-in value. It removes an existing Creative Stage Arc install, keeping its settings. Uninstalling removes the program, shortcuts, sign-in value, notification app ID and unpacked files, and asks before deleting your settings.
