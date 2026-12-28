# GoPanel
For your Legion Lenovo Go S, don't come to email me to make difference versions of handheld.
I only make versions of what I have. Not for other people hopefully.
You might need to disable Windows's Smart App Control for access to open.
This only controls buttons on your handheld, and adds a task schedule to make the app run faster. (If you check the box in setup)

I am not responsible for any damages if caused
Go Panel provides some control of the Lenovo Legion Go S from Windows. A button on the top right of the device will show this overlay in (hopefully) a BIOS like fashion. Go Panel itself is a simple Windows Forms application and has no effect on firmware.

**Go Panel 2.7 by Nachoguy** | Windows x64 | C# |.NET Framework 4.8

Install Go Panel

1. If Go Panel is running, right-click the system tray icon and pick **Exit**.
2. Run the installer, **GoPanel-Setup-2.7-Nachoguy.exe**. Agree to the [MIT License](LICENSE.txt) to install.
3. The next screen, **Startup and shortcuts**, let's you (de)select **Allow Go Panel to start at sign-in using Task Scheduler**. Neither of these options will be selected by default. If you do not select the startup option, any existing method to start Go Panel will be preserved, including a task to start an earlier version.
4. Once you are happy with the above, hit **Install** and check the following dialog.

The above runs in the context of the current user. If you select the startup option, the task will use the currently signed in user's context and run with that user's permissions. The task is started immediately, runs on battery and does not require stored credentials. The panel will thus be available on your interactive desktop. You can view the created task in the Task Scheduler Library under **GoPanel**. Check its **Actions**. See [startup and removal](docs/Input.md#startup-and-removal) for future changes to this.

Build the app

Assuming you have a 64-bit version of Windows and the.NET Framework C# compiler available on your machine, you can build from the source in the `build` directory of this project by running:

```bat
build.cmd

```

The above will produce `build\GoPanel.exe`. Go Panel uses Windows Forms, XInput and Windows Raw Input. There are no external dependencies on NuGet packages.

Alternatively, you can open the [GoPanel.csproj](GoPanel.csproj) file in Visual Studio if you have the.NET desktop development workload and the.NET Framework 4.8 targeting pack installed. In Visual Studio, select **Release** to build the portable executable.

Set up the controller

1. You will need to close any running games, then run Go Panel and select the XInput device you want to use.
2. When instructed, press and release each of the front buttons, then press them four times in the same sequence. If a different menu is displayed, address the conflicting mapping first.
3. Finally, choose the actions you want to bind to these buttons and hit **Save and enable**.
4. Open the panel using the top-right button or **Ctrl + Alt + F10**. Use the D-pad or left stick to move, **A** to confirm and **B** to exit. Left and Right cycle between tabs.

| Button | Default action |
| --- | --- |
| Top left | Start menu |
| Bottom left | Windows touch keyboard |
| Top right | Open or close Go Panel |
| Bottom right | Task Manager |
| Y1 and Y2 | Disabled until assigned |

Rear buttons

On the **Buttons** tab, open either **Y1** or **Y2** and press **A** then use Left/Right to pick an action and press **A** to confirm. If a matching paddle is requested, press it. You can press **B** to cancel. Rear actions for a paddle can be tested live without activating them.

![Buttons tab with separate Y1 and Y2 settings and a live input test](docs/buttons.png)

Games and input

- **Fullscreen** is an F11 send, allowing the foreground application to take action.
- In **Direct mode** a game may still intercept controller input, so pause it while configuring. Borderless windowed is recommended.
- **Legion Space** may still perform shortcuts, check for double-triggered actions.
- **Handheld Companion** routing can be disabled and needs a separate layout. See [input modes and troubleshooting](docs/Input.md).

Check the build

```bat
tests\Check.cmd

```

When executed, this will rebuild the application and run its internal `/test` and `/preview` suite. Tests include binding checks, overlay and tab/touch interaction, save/cancel of edits in memory, and simulated direct and routed paddle inputs. Output is in `build\`, including preview images and `verified.txt`. The startup tests perform task, conflict, migration and rollback tests in memory; startup actions in Windows are not modified.

Build the installer

Requires Inno Setup 6 (tested with 6.7.3). From the project directory run one of the following, the latter allowing a non-standard compiler:

```bat
installer\BuildSetup.cmd
installer\BuildSetup.cmd "C:\Tools\Inno Setup 6\ISCC.exe"

```

A rebuilt application will be installed by the above as `build\GoPanel-Setup-2.7-Nachoguy.exe`. If the `GoPanel` task to be created has a matching (i.e. Byte-for-byte) file elsewhere, that will be used for its shortcuts. A newly built application will almost certainly differ.

Use `/AcceptLicense=yes` to install silently. The wizard is the only way to trigger Task Scheduler reconfiguration. Both the installer and application have Nachoguy listed in their file information. Neither is signed.

License

[MIT License](LICENSE.txt) Copyright (c) 2026 Nachoguy

Source map

| File | Responsibility |

| --- | --- |

| [Deck.cs](src/Deck.cs) | Entry point, tray icon, four-button setup and action dispatch |
| [Bios.cs](src/Bios.cs) | Fullscreen overlay, navigation, themes and preview checks |
| [Rear.cs](src/Rear.cs) | Rear actions, live test and mapping storage |
| [Raw.cs](src/Raw.cs) | Legion HID reports and routed hotkeys |
| [Pad.cs](src/Pad.cs) | XInput state |
| [WindowActions.cs](src/WindowActions.cs) | Target window tracking and keyboard shortcuts |
| [Startup.cs](src/Startup.cs) | Per-user startup, task checks and rollback |
| [GoPanel.iss](installer/GoPanel.iss) | Setup wizard, shortcuts and uninstallation |
| [Artwork.cs](installer/Artwork.cs) | Standalone generator for the included icon and wizard images |

Go Panel is a third party application for the Legion Go S.
