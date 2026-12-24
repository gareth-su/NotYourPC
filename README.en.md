<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/brand/cover-dark.svg">
  <img src="docs/brand/cover-light.svg" alt="NotYourPC" width="100%">
</picture>

<p align="center">
  <strong>Hide your desktop. Keep background tasks running.</strong><br>
  v0.5.0-beta.2 · Windows 10 / 11 x64 · Portable · Offline by default · MIT
</p>

<p align="center">
  <strong><a href="https://github.com/gareth-su/NotYourPC/releases/download/v0.5.0-beta.2/NotYourPC-0.5.0-beta.2-win-x64.zip">Download for Windows x64 (ZIP)</a></strong> &nbsp;·&nbsp; <a href="https://github.com/gareth-su/NotYourPC/releases/tag/v0.5.0-beta.2">Standalone EXE and checksums</a>
</p>

<p align="center">
  <a href="#quick-start">Quick start</a> &nbsp;·&nbsp; <a href="docs/GUIDE.en.md">User guide</a> &nbsp;·&nbsp; <a href="SECURITY.md#before-you-leave">Privacy &amp; security</a> &nbsp;·&nbsp; <a href="README.md">简体中文</a>
</p>

Use a shortcut of your choice to cover your screen during a build, a download or a Codex session in a shared workspace. NotYourPC runs independently and needs no administrator privileges.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/dark-english.png">
  <img src="docs/english.png" alt="Overview with the protection method, cover, idle timer and F10 shortcuts" width="100%">
</picture>

## Quick start

Requires **.NET Framework 4.8**. This preview has no Windows code signature. If you have the source, [build a portable ZIP](docs/BUILD.md#build-on-windows).

1. **Run the app.** Quit any earlier version from the tray. Extract the ZIP to a permanent folder and run `NotYourPC.exe`. To switch to English, open **偏好设置 → 软件外观**, choose **English** and save.
2. **Try a preview.** Go to **Protection → Cover → Full-screen preview**. Check every monitor. Use the return shortcut to finish early or wait 15 seconds.
3. **Step away.** By default, double-tap <kbd>F10</kbd> to enter and again to return. Change either shortcut under **Protection → Entry & return**. Check the screen before leaving. Regular sessions have no countdown. Without a PIN, holding <kbd>Esc</kbd> for 5 seconds also brings you back.

## Which method fits your task?

| Task | Choose | What happens |
| --- | --- | --- |
| Builds, downloads or background agents | **Isolated desktop** (default) | Windows switches to a separate desktop. Background jobs usually continue. Apps that need focus may pause. |
| Computer Use needs screenshots or clicks | **Overlay** (experimental) | The original desktop stays active. Enable capture and click-through separately under **Method**. |

> **Alt + Tab can reveal window titles and thumbnails over the overlay.** Keystrokes still reach your apps. Click-through also lets your mouse operate them. With capture allowed, recordings and screen shares can show the desktop. For sensitive work, lock Windows and require sign-in. [See test coverage](docs/COMPATIBILITY.md)

## Make it yours

Both methods share the same cover options. Show a clock and a note on your main monitor while keeping a second screen black. Choose a solid color or local photos, then save your setup as a preset.

| Clock and message | Entry shortcut | Power settings |
| :---: | :---: | :---: |
| <picture><source media="(prefers-color-scheme: dark)" srcset="docs/dark-english-clock.png"><img src="docs/english-clock.png" alt="Clock and message" width="100%"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="docs/dark-english-entry.png"><img src="docs/english-entry.png" alt="Entry shortcut" width="100%"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="docs/dark-english-power.png"><img src="docs/english-power.png" alt="Power settings" width="100%"></picture> |

Set an idle timer, launch at sign-in or adjust sleep prevention from Overview. Press <kbd>Ctrl</kbd> + <kbd>K</kbd> to search. Open `docs/demo.html` in the extracted folder for the full offline gallery with Chinese navigation.

## Common questions

**How do I update?** Open **Preferences → About → Updates** and click **Check for updates**. To see beta and release candidate builds, select **Include beta & RC** and save. Automatic checks are off by default. [Update guide](docs/GUIDE.en.md#updates)

**Can Windows still go to sleep?** By default the app asks Windows to delay idle sleep. Closing the lid, choosing Sleep or running low on battery can still interrupt jobs. Turning off the display alone leaves the computer awake.

**Why didn't F10 work?** Release the key between taps and press it again within 600 ms. On some laptops, hold <kbd>Fn</kbd> as you tap. The foreground app can receive F10 too. If you use it for debugging, choose a key combination under **Protection → Entry & return**.

**How do I quit?** Closing settings leaves the shortcut active. Once you return, right-click the crescent icon in the system tray and choose **Quit**.

[Guide and command line](docs/GUIDE.en.md) · [Build and test](docs/BUILD.md#build-on-windows) · [Roadmap](docs/ROADMAP.md) · [Contribute](CONTRIBUTING.md#contributing) · [Changelog](CHANGELOG.md) · [MIT License](LICENSE) · © 2026 gareth-su
