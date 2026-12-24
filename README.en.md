# dontouchmypc

[简体中文](README.md) · [Compatibility](docs/COMPATIBILITY.md) · [Walkthrough](docs/demo.html)

An offline tray utility for casual privacy during long-running tasks on Windows 10/11 x64. Requires .NET Framework 4.8. No installation or administrator access required. The preview build is unsigned.

**Before you step away**  Alt + Tab can reveal window titles and thumbnails over the desktop overlay. Choose the isolated desktop for background tasks. Lock Windows and require sign-in for sensitive work.

![Settings](docs/english.png)

## About and licensing

Open **Preferences → About** for the version, copyright and [privacy details](SECURITY.md). Select **MIT License** to read or copy the [full terms](LICENSE) offline. The standalone EXE includes the same notice. Keep the copyright and permission notice when redistributing the software.

## First run

Quit any earlier dontouchmypc or AwayLock instance from the tray first. Run dontouchmypc.exe. To switch languages, open 偏好设置 → 软件外观, choose English and save at the top right. Preview System, Light, Dark or six color themes in Preferences → Appearance. Save to keep the theme. Run checks in Preferences, then select Protection → Cover → Full-screen preview. Press F10 twice within 600 ms to enter and again to return. Release between presses. Use Fn if needed. The foreground application can still see both entry presses. Use a chord while debugging. Hold Esc for 5 seconds for an emergency return without a PIN. Closing settings leaves the tray active.

Isolated desktop is the default. Desktop capture, video and automation may be interrupted by a desktop switch. Overlay is experimental and leaves keyboard input active. Windows, notifications and applications can appear on top. Capture exclusion can expose the real screen to sharing and recording software. Click-through allows local input and desktop automation. Dimming and unmasked displays can expose content. These features are opt-in.

An optional local PIN requires two successful trials, one with each credential. Store the 12-digit recovery code separately. Use it in place of the PIN to return or change the PIN. Esc opens verification when a PIN is active. This is not an OS security boundary. Check every monitor before leaving.

Shortcut conflicts remain visible until resolved. Release the conflicting chord and choose Retry shortcut. Unexpected exits open a report. The latest warning stays available in the running app until acknowledged or cleared. Holding Esc in a PIN trial opens verification. The trial still ends at 15 seconds without granting credit for an unverified credential.

## Overview and drafts

Use Ctrl+K inside the window to find a setting by name, press Enter to open the first result or Esc to exit search. Only built-in labels and aliases are searched. The clock shows local time with an orange mark for seconds. Edit the cover, style, idle delay, keep-awake request and launch at sign-in directly on Overview. Save to apply. Hover over the keys to see entry and recovery instructions. The fixed-aspect preview in Protection never captures your desktop. Test physical coverage before leaving. Full-screen preview and Test return use the draft for up to 15 seconds. They apply your audio settings and return you to the same editor. Save appears at the top right for pending changes or required review. Saving succeeds silently. Discard edits restores active settings after confirmation. Presets already stored and records already cleared are unchanged.

Protect now uses active settings. With edits it becomes Save & protect. Closing the window leaves the draft in memory until the app exits. Find sign-in in Automation, presets in the sidebar, PIN under Protection → Entry & return → Return, and clear records under Reports → History.

If the app recovers a missing or damaged settings file from its backup, review it and choose Save to rebuild the file. Previews never write history. A preview writes a diagnostic entry only when logging is enabled in both the saved settings and the draft.

## Use and automation

For Computer Use, stop recording and sharing. Choose **Protection → Method → Overlay**. Enable capture to let compatible tools see the original desktop. Enable click-through to let clicks reach the original windows, including clicks from your mouse. Enable both for tasks requiring screenshots and clicks. The keyboard remains active even with both switches off. Recording, screen sharing and remote connections may expose the desktop. Check opacity, uncovered displays and the screen-off timer separately. Neither switch changes these settings or configures Codex. Switching to the isolated desktop turns both switches off. A return PIN requires the isolated desktop.

Pointer effects may show. Try 15 seconds with a harmless window and check physical coverage and automation. Save or Save & protect also affects automatic entry. See the [test scope](docs/COMPATIBILITY.md).

## Shortcuts, backgrounds and presets

In Protection → Entry & return, switch between Enter and Return in place. The two shortcuts on Overview open the corresponding tabs. Both support a double tap, a two-second hold, Ctrl + Shift with F2–F11 or a modifier pair with A–Z. Enabling sync adopts the return gesture and key. You can then edit the shared shortcut from either tab. Turning sync off restores the separate entry binding. The optional PIN applies only to returning from an isolated desktop. Legacy configurations keep their existing gestures.

Both methods share the same cover. Choose Fade to black, Solid color, Clock, Custom image or Message only in Protection → Cover → Style. Solid color defaults to black. Choose a color on the palette or type a six-digit hex code. Clock and Fade show the font, date, message and text color controls in place. Drag the brightness and font size sliders to preview your changes. Text stays in the selected position. An empty standalone note leaves the screen black. Select Custom image to choose up to 20 local JPG or PNG files (25 MB and 40 MP each). With two or more files, turn on Slideshow and choose an interval from 5 seconds to 5 minutes. Turning it off keeps all images and shows the first. The thumbnail shows the first image. Use a 5-second interval for full-screen preview. Choose fill or fit and optionally show the clock and note. Transparent pixels and unreadable custom images fall back to black. Multiple clock backgrounds form a slideshow for Clock and Fade to black. Secondary displays default to black. Per-display Clock and Message only override a solid fill with text on black. Image only shows black if the current style has no image. Only an overlay can leave a display uncovered. Older isolated settings retain their previous appearance and remember unused photo paths.

Open Presets in the sidebar. Start with six empty slots. Choose your settings, select a slot, enter a name and save. You can rename, replace or clear it. Existing saved slots remain available. Loading a preset edits your draft and retains shortcuts, PIN, sign-in, history and automation choices. Selecting one in the tray starts it directly.

Automatic entry is skipped while settings are open. Input during the 10-second warning cancels entry. A power request can defer idle sleep. Lid close, manual sleep, updates or low battery can interrupt jobs. Audio options are off by default. Without a system media session, the overlay can also pause an audible foreground video in Douyin for Windows 8.8.1. Keep focus on the video and double-tap F10. The app directs Space to that window and checks audio peaks. Avoid text fields. Silent segments, focus changes and manual playback changes can affect detection and resume. Check audio after device changes or an abnormal exit.

With the tray running, pipe `./dontouchmypc.exe --status` into Out-String in PowerShell. Use `--protect [--preset 1-6] [--pid PID]`. Empty slots are rejected. Legacy slot aliases still work with stored presets. A specified process ending releases the awake request but does not uncover the screen. No unlock command exists. Accepted means queued. Verify visually.

Local data is under %LOCALAPPDATA%\dontouchmypc. Turn off startup in settings before deleting the binary. Optional history is local. The app does not log keystrokes. See [privacy](SECURITY.md).

When media skipping is enabled, automatic entry checks for audible foreground Douyin playback before and after the countdown. Only a manual overlay shortcut can send Space to Douyin.

## Build

Run `.\Build.ps1 -Test` in Windows PowerShell 5.1. It uses the in-box Framework64 compiler. Run `.\Package.ps1` to build the portable archive and checksums. Hidden desktop tests are opt-in. See [compatibility](docs/COMPATIBILITY.md), [changelog](CHANGELOG.md) and [MIT license](LICENSE).
