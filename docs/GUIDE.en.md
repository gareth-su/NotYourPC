# NotYourPC user guide

[Home](../README.en.md) · [简体中文](GUIDE.md) · [Build](BUILD.md#build-on-windows) · [Compatibility](COMPATIBILITY.md) · [Privacy](../SECURITY.md#before-you-leave)

Start with the **isolated desktop** for background tasks. If you need screenshots and clicks on the original desktop, read [Using the overlay](#using-the-overlay) first. For sensitive work, lock Windows and require sign-in.

## First run

**Upgrading from dontouchmypc?** If you enabled launch at sign-in, turn it off in the old version and save before quitting from the tray. Enable it again in NotYourPC if needed. Update shortcuts and scripts to point to `NotYourPC.exe`.

1. Quit any earlier version of NotYourPC or AwayLock from the tray. Extract the portable ZIP and run `NotYourPC.exe`. The unsigned preview requires Windows 10 or 11 x64 and .NET Framework 4.8.
2. To change the language, open **偏好设置 → 软件外观**, select **English** and save at the upper right. You can also preview the system theme, light, dark or six color schemes.
3. Run the checks under **Preferences**. Open **Protection → Cover → Full-screen preview**. Check every monitor, then tap F10 twice within 600 ms, releasing between taps. Try Fn if needed. The preview ends after 15 seconds and applies your audio settings.
4. Test entry from your desktop using the shortcut. Regular sessions have no timeout. To return, double-tap F10 again or hold Esc for 5 seconds. If a PIN is enabled, either action opens verification.

## Overview and drafts

Press Ctrl+K to find a setting by name. Press Enter to open the first result or Esc to exit search. Only built-in labels and aliases are searched.

The clock shows local time with an orange mark for seconds. Edit the cover, style, idle delay, keep-awake request and launch at sign-in directly on Overview. Save to apply. Hover over the keys to see entry and recovery instructions. The fixed-aspect preview in Protection never captures your desktop. Test physical coverage before leaving.

Full-screen preview and Test return use the draft for up to 15 seconds. They apply your audio settings and return you to the same editor. Save appears at the top right for pending changes or required review. Saving succeeds silently. Discard edits restores active settings after confirmation. Presets already stored and records already cleared are unchanged.

Protect now uses active settings. With edits it becomes Save & protect. Closing the window leaves the draft in memory until the app exits. Find sign-in in Automation, presets in the sidebar, PIN under Protection → Entry & return → Return, and clear records under Reports → History.

If the app recovers a missing or damaged settings file from its backup, review it and choose Save to rebuild the file. Previews never write history. A preview writes a diagnostic entry only when logging is enabled in both the saved settings and the draft.

## Entry and return

In Protection → Entry & return, switch between Enter and Return in place. The two shortcuts on Overview open the corresponding tabs. Both support a double tap, a two-second hold, Ctrl + Shift with F2–F11 or a modifier pair with A–Z. Enabling sync adopts the return gesture and key. You can then edit the shared shortcut from either tab. Turning sync off restores the separate entry binding. The optional PIN applies only to returning from an isolated desktop. Legacy configurations keep their existing gestures.

The foreground app can receive the entry key too. Choose a chord when debugging or playing games. Shortcut conflicts remain visible until resolved. Release the conflicting chord and choose Retry shortcut.

### PIN and recovery

Set a 6–10 digit PIN under **Protection → Entry & return → Return**. Store the 12-digit recovery code separately. Choose **Test return** and return early with your PIN. Repeat with the recovery code. Both checks must pass before you can save the new PIN.

Holding Esc opens verification. Letting a trial time out does not verify a credential. You can also use the recovery code to change your PIN. Five incorrect attempts trigger a 30-second delay. If you lose both codes while protected, signing out of Windows can cost you unsaved work.

## Covers and displays

Both methods share the same cover. Choose Fade to black, Solid color, Clock, Custom image or Message only in Protection → Cover → Style. Solid color defaults to black. Choose a color on the palette or type a six-digit hex code. Clock and Fade show the font, date, message and text color controls in place. Drag the brightness and font size sliders to preview your changes. Text stays in the selected position. An empty standalone note leaves the screen black.

**Photos.** Select Custom image to choose up to 20 local JPG or PNG files (25 MB and 40 MP each). With two or more files, turn on Slideshow and choose an interval from 5 seconds to 5 minutes. Turning it off keeps all images and shows the first. The thumbnail shows the first image. Use a 5-second interval for full-screen preview. Choose fill or fit and optionally show the clock and note. Transparent pixels and unreadable custom images fall back to black. Multiple clock backgrounds form a slideshow for Clock and Fade to black.

**Multiple displays.** Secondary displays default to black. Per-display Clock and Message only override a solid fill with text on black. Image only shows black if the current style has no image. Only an overlay can leave a display uncovered. Older isolated settings retain their previous appearance and remember unused photo paths.

## Using the overlay

**Alt + Tab may expose window titles and thumbnails.** Notifications and other windows can also appear above the cover. Switching desktops can interrupt video, screen capture or tools that depend on focus.

For Computer Use, stop recording and sharing. Open **Protection → Method → Overlay**.

- **Reveal the desktop to compatible capture tools** lets compatible tools see the original desktop. Recordings, screen shares and remote connections can expose it too.
- **Allow clicks through the overlay** lets clicks reach the original windows, including clicks from your own mouse. Keystrokes still reach apps even with both switches off.

Enable both for tasks requiring screenshots and clicks. Neither switch starts or configures Codex. Check opacity, uncovered displays and the screen-off timer separately. Switching to the isolated desktop turns both switches off. A return PIN requires the isolated desktop.

Pointer effects may show. Try 15 seconds with a harmless window and check physical coverage and automation. Save or Save & protect also affects automatic entry. See the [test scope](COMPATIBILITY.md).

## Presets, automation and power

Open Presets in the sidebar. Start with six empty slots. Choose your settings, select a slot, enter a name and save. You can rename, replace or clear it. Existing saved slots remain available. Loading a preset edits your draft and retains shortcuts, PIN, sign-in, history and automation choices. Selecting one in the tray starts it directly.

Automatic entry is skipped while settings are open. Input during the 10-second warning cancels entry. A power request can defer idle sleep. Lid close, manual sleep, updates or low battery can interrupt jobs. Keep the executable in a permanent folder if you enable launch at sign-in. Re-enable that option after moving the file.

## Audio and Douyin

Audio options are off by default. The app can mute the default output or pause a Windows media session. It only tries to resume sessions it paused. Check audio after device changes or an abnormal exit.

When media skipping is enabled, automatic entry checks for audible foreground Douyin playback before and after the countdown. Only a manual overlay shortcut can send Space to Douyin. With no system media session, the overlay can pause an audible foreground video in Douyin for Windows 8.8.1. Enable playback pause and, if desired, resume on return. Keep focus on the video and double-tap F10. The app directs Space to that window and checks audio levels without recording. Avoid text fields. Silent segments, focus changes and manual playback changes can affect detection and resume. Background playback, live streams and other versions may behave differently.

## Command line

With the tray running, use PowerShell. The status command pipes the GUI program's response into the console. The second and third examples start protection and require saved presets in the indicated slots.

~~~powershell
.\NotYourPC.exe --status | Out-String
.\NotYourPC.exe --protect --preset 2 | Out-String
$job = Start-Process -FilePath "powershell.exe" -ArgumentList "-NoProfile -Command Start-Sleep -Seconds 60" -WindowStyle Hidden -PassThru
.\NotYourPC.exe --protect --preset 3 --pid $job.Id | Out-String
~~~

Use slots 1–6. Empty slots are rejected. Legacy slot aliases still work with saved presets. When the specified process ends, the app releases its sleep prevention request and keeps the cover in place. There is no remote unlock command.

An `accepted` response means the request was queued. Check the display before leaving. The `session-active` state includes startup and recovery. Exit codes are 0 for success, 2 for no running instance, 3 for busy, 4 for refusal, 5 for timeout or unavailability and 64 for incorrect usage.

## Troubleshooting and removal

An unexpected exit opens a report. Check the screen immediately. The latest warning stays visible until acknowledged or cleared.

Fresh installs store settings, presets and optional history under `%LOCALAPPDATA%\NotYourPC`. If only the old `%LOCALAPPDATA%\dontouchmypc` folder exists, the app keeps using it. If both exist, it uses the new one. On first run, the app can import earlier AwayLock settings. Keep the `.good` backups. History and diagnostics are off by default. The app does not log the keys you type. See [privacy and local data](../SECURITY.md#local-data-and-controls).

To remove the app, turn off launch at sign-in, save and quit from the tray. Delete the executable. Delete the data folder only if you also want to remove your settings and records.

## Updates

Open **Preferences → About → Updates** or search for **Check for updates** with Ctrl + K. Stable releases are the default. Select **Include beta & RC** and save to receive preview releases. For builds older than 0.5.0-beta.2, quit from the tray and replace the EXE manually once.

1. Read the release notes and choose **Download update**, **Remind me tomorrow** or **Skip this version**. Check manually to reconsider a skipped version. Reminders appear when the app runs on or after the next day.
2. Save or discard drafts and end protection before choosing **Restart and install**. Only NotYourPC restarts. Quitting before installation discards the download.
3. After verifying the update signature and file contents, the app replaces only `NotYourPC.exe`. Settings, presets and startup paths stay in place. Download the portable ZIP to refresh bundled documentation.

Automatic checks default to off. When enabled, the app checks at most once every 24 hours while running and defers checks during protection. Notifications appear in Preferences and the tray menu. Protection works offline.

Keep the original filename in a trusted, writable local folder. Retry if verification fails. If the new app exits during startup, the helper tries to restore the previous build. If startup hangs, it leaves a `.NotYourPC-*.exe.bak` backup beside the EXE. Once the app has exited, you can also download a trusted copy, check its hash and replace the executable manually.

## About and licensing

Open **Preferences → About** for the version, copyright and [privacy details](../SECURITY.md#before-you-leave). Select **MIT License** to read or copy the [full terms](../LICENSE) offline. The standalone EXE includes the same notice. Keep the copyright and permission notice when redistributing the software.

[Build and test](BUILD.md#build-on-windows) · [Changelog](../CHANGELOG.md) · [Home](../README.en.md)
