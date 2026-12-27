# Input modes and troubleshooting

## Direct mode

Select the connected XInput slot in **Buttons > Front button setup**. Windows Raw Input supplies the Legion keys and rear paddles from device `1A86:E310`. XInput supplies View, Menu and controller navigation. The four-button check must pass twice before the app enables the mappings.

If a press opens a competing menu, check for a button swap or another assignment in Legion Space. A game that reads background input can still react while the overlay has focus. Test with the game paused.

## Optional Handheld Companion routing

For compatible layouts, assign a single non-repeating shortcut to each button. This is a manual configuration to test on the device. Go Panel does not install Handheld Companion or virtual controller drivers.

| Button | Shortcut |
| --- | --- |
| Top left | Ctrl + Alt + F5 |
| Bottom left | Ctrl + Alt + F6 |
| Top right | Ctrl + Alt + F7 |
| Bottom right | Ctrl + Alt + F8 |
| Y1 / L4 | Ctrl + Alt + F9 |
| Y2 / R4 | Ctrl + Alt + F11 |

Keep **Ctrl + Alt + F10** available for Go Panel. In front button setup, enable Handheld Companion routing and complete both test passes. For the foreground profile targeting `GoPanel.exe`, keep the shortcuts above and send arrow keys for D-pad, Enter for A and Escape for B. In routed mode Go Panel ignores XInput navigation.

Check that a game menu stays still while the overlay is open and resumes responding when the overlay closes. If the game also receives the original controller events, input isolation is unavailable with that configuration.

## Local preferences

Go Panel stores its files under `%LOCALAPPDATA%\GoPanel`.

| File | Contents |
| --- | --- |
| `profile.txt` | Validated front bindings, actions, controller slot and input mode |
| `bios.ini` | Overlay preferences |
| `rear.ini` | Direct Y1 and Y2 actions |
| `rear-routed.ini` | Routed Y1 and Y2 actions |

## Startup and removal

- Setup changes startup only if you check **Allow Go Panel to start at sign-in using Task Scheduler**. A compatible existing task for a recognized previous version keeps its trigger, power settings and priority. Setup updates its app path and records the previous path in the task. If Windows denies the change, check the final setup message. A task with a conflicting action or account stays untouched.
- When Task Scheduler manages startup, the sign-in option in front button setup is read-only. With no task, you can explicitly enable that separate option to use the `GoPanel` value in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. The installer removes a recognized duplicate Run entry only after confirming the scheduled app path.
- To stop launching Go Panel automatically, disable the **GoPanel** task in Task Scheduler Library. If you enabled the separate startup option in the app, clear it there.
- To uninstall, exit Go Panel using its tray menu and select **Settings > Apps > Installed apps > Go Panel > Uninstall**. Uninstall keeps your profile and external app copies. It removes its own task or points a migrated task back to the recognized older app if it still exists. An unrelated or manually redirected task is left alone. You can review the resulting path in **Task Scheduler Library > GoPanel > Actions**.

## Other controls

- The touch keyboard uses the Windows keyboard layout. Choose the docked layout for the bottom edge.
- Screenshot sends Windows + Print Screen.
- Close asks for confirmation and sends the active window a close request.
- Exclusive fullscreen, protected windows and elevated apps can interfere with the overlay.

## Device references

- [Lenovo Legion Go S user guide](https://download.lenovo.com/pccbbs/pubs/legion_go_s_8arp1/user_guide/en/go_s_win.html)
- [Handheld Companion controller definitions](https://github.com/Valkirie/HandheldCompanion/blob/main/HandheldCompanion/Controllers/Lenovo/LegionControllerS.cs)
- [Handheld Daemon button definitions](https://github.com/hhd-dev/hhd/blob/master/src/hhd/device/legion_go/slim/const.py)
