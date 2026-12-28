<div align="center">

<img src="src/OpenHub.App/OpenHub.svg" width="72" alt="">

# <a href="https://github.com/mdrzn/openhub-windows/releases"><img align="right" height="20" src="https://img.shields.io/github/downloads/mdrzn/openhub-windows/total?color=2ea44f" alt="Release downloads"></a> <a href="README.it.md" title="Italiano"><img align="right" width="22" height="22" src="https://github.githubassets.com/images/icons/emoji/unicode/1f1ee-1f1f9.png?v8" alt="IT"></a><a href="README.md" title="English"><img align="right" width="22" height="22" src="https://github.githubassets.com/images/icons/emoji/unicode/1f1ec-1f1e7.png?v8" alt="EN"></a>&nbsp; OpenHub for Windows

**Tune your Logitech gear from one tray app.**

[Download for Windows x64](https://github.com/mdrzn/openhub-windows/releases/tag/v0.16.3) · [Device support](#device-support) · [Screenshots](#screenshots) · [Build](#build-from-source)

![OpenHub tour showing the device gallery, mouse assignments, lighting, keyboard painting, speakers, headset, sync and camera controls](docs/images/tour.gif)

</div>

Pick a device, click a lighting zone and try a colour. Paint WASD as a group, set a quieter subwoofer level for nighttime or see the headset volume when your speakers are still the default output. OpenHub stores your profiles locally and can switch between them as you move between apps.

## Get started

1. Download **OpenHub-0.16.3-win-x64.zip** from [Releases](https://github.com/mdrzn/openhub-windows/releases/tag/v0.16.3). Extract the archive and run **OpenHub.exe**. The build includes the .NET runtime. Run it as a regular Windows user.
2. Start in preview mode. If G HUB is installed, OpenHub can read its local settings. Review the imported profiles, application names and suggested shortcuts. Save your profile before enabling live control.
3. Quit G HUB, including its background agent. Open the **…** menu in OpenHub and choose **Enable control**. The Desktop profile applies when no application matches.
4. Open **Lighting**. Changes preview on connected hardware when you edit the active profile. Choose **Save lighting** to keep them or **Revert** to discard them. Use **Ctrl+Z** and **Ctrl+Y** to compare edits.

Closing the window keeps OpenHub in the tray. To switch back to G HUB, use **Release devices** or **Quit** from the tray first. OpenHub attempts to restore the previous mouse sensitivity and report rate, then returns lighting to the firmware.

## Assign a shortcut

Open **Shortcuts** on the G502 HERO or G512. Drag an action from the library onto a button, or select a button and click an action. Search across categories or turn on **Macro** to build a sequence.

Right-click an assigned button or its label and choose **Remove assignment** for that button. You can also use the red removal button beside the selected action. **Undo** reverses the last change. Choose **Save profiles** to apply your edits.

## Device support

This preview targets specific USB devices. Check the product ID in Windows Device Manager if a similar model does not appear.

| Device | USB PID | Controls |
| --- | --- | --- |
| G502 HERO wired | C08B | DPI, polling rate, button test, shortcuts, independent DPI bars and logo |
| G512 | C33C | Per-key RGB, groups, drag selection, effects and function-key shortcuts. The on-screen layout is Italian ISO. |
| G560 | 0A78 | Four lighting zones, speaker volume and mute, fixed bass or separate day and night levels |
| G733 | 0B1F | Battery, two lighting zones, power settings, microphone level and a headset volume overlay |
| C920 | 082D | Live preview, zoom, focus, exposure, colour controls and local presets |

**Limits.** Driver support varies. G560 EQ and DTS are unavailable. Shortcut bindings can coexist with the original button action. Review them before arming them. Profiles are applied by the app while it runs. The firmware centre checks Logitech listings and can prepare selected verified vendor updaters. OpenHub does not flash firmware itself.

**Artwork.** Device photos in these screenshots come from a local G HUB installation. They are not bundled in the executable. OpenHub also checks `%APPDATA%\OpenHub\Artwork` for local images named `front_hero.png`, `side_hero.png`, `G502.png`, `G512.png`, `G560.png`, `G733.png` and `C920.png`. Lighting overlays depend on the matching image layout.

### Help test a device (0.16 preview)

The gallery shows supported hardware detected on this PC. Choose **Show offline** to browse the rest of the catalog. **Refresh** checks for changes immediately. Unknown product IDs never enable hardware controls.

1. Leave live control off. Wake your device and open **Devices → Device support**. Pick the matching Logitech interface. Unverified products appear first. Use **Rescan** after connecting a device.
2. Run **Check this device** for a cable or dedicated interface. Try **Check devices on a shared receiver** for a shared receiver. This reads slots 1–6, including other paired devices that respond. Standard HID devices and webcams may have no HID++ interface.
3. Choose **Run read-only checks**. A stable result means two protocol and feature-table reads agreed. It does not validate button mappings, lighting or any other control. A timeout can mean sleep, an empty slot or an unsupported protocol.
4. Review the report. It contains product and usage codes, protocol versions, addresses, feature metadata and check results. This combination can reveal your hardware setup. Remove unrelated slots before posting. No report is sent automatically.
5. Choose **Copy short reply** for a chat or Reddit reply, **Copy report** for full details, or **Save .txt** for an attachment. Reply wherever you found OpenHub. Mention the device model, how it connects and which control you need. No GitHub account is required for these options.

If you prefer GitHub, search [existing issues](https://github.com/mdrzn/openhub-windows/issues) and add a comment or open a **Device support** issue. Include the model, connection, most useful missing control and whether you can test it. If nothing appeared, report that instead.

## Screenshots

Click any screenshot to view it at full size. The tour uses a sample Desktop profile.

| Device gallery | Mouse sensitivity and assignments |
| --- | --- |
| [![Device gallery](docs/images/devices.png)](docs/images/devices.png) | [![G502 button map and DPI](docs/images/mouse.png)](docs/images/mouse.png) |
| **G502 lighting** | **G512 per-key editor** |
| [![DPI bars and logo](docs/images/lighting.png)](docs/images/lighting.png) | [![WASD selected on the keyboard](docs/images/keys.png)](docs/images/keys.png) |
| **G560 speaker zones** | **G733 headset lighting** |
| [![Speaker lighting](docs/images/speakers.png)](docs/images/speakers.png) | [![Headset lighting](docs/images/headset.png)](docs/images/headset.png) |
| **Sync lighting** | **C920 controls** |
| [![Sync lighting effects](docs/images/sync.png)](docs/images/sync.png) | [![Camera controls with preview stopped](docs/images/camera.png)](docs/images/camera.png) |

## Everyday controls

- **G502** · Click a label on the mouse to assign a shortcut. All three DPI bars can stay lit regardless of the sensitivity. The logo has its own effect.
- **G512** · Drag to select keys, Ctrl-click to refine the selection or choose a group. Change the base colour to preserve individually painted keys.
- **G560** · Under Sound, save a fixed bass level or choose Auto. Day runs from 09:00 to 23:00 local time. Each period has its own slider.
- **G733** · Turn on the headset overlay to see volume changes from the wheel even while speakers are the default output.
- **C920** · Choose Preview, then adjust Lens or Image while watching the feed. These changes go directly to the driver. Undo session restores prior values. Leaving the page, minimizing or hiding OpenHub stops the feed.
- **Sync lighting** · Wave, Pulse, Screen and Audio temporarily override device colours, including zones set to Off. Stop sync to restore profile lighting.

## Privacy and local data

Profiles, application rules, camera presets and widget status live under `%APPDATA%\OpenHub`. The importer opens G HUB's settings database read-only. App switching matches the foreground executable name. Screen sync samples display colours, Audio sync uses playback audio and camera preview processes video locally. Firmware checks contact Logitech support.

Before filing an issue, remove personal paths, application names, serial numbers and device identifiers from diagnostic output. Keep profile files, USB captures and probe dumps private.

## Build from source

Use the .NET 10 SDK selected by [global.json](global.json). Run these commands from the repository root in PowerShell.

```powershell
dotnet build OpenHub.slnx -c Release
dotnet test tests/OpenHub.Core.Tests -c Release
dotnet publish src/OpenHub.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -o dist/app
```

The WPF application runs on Windows. The solution also supports cross-compilation with `bash scripts/publish-app.sh` when the SDK is installed under `$HOME/.dotnet`. That script builds the app and the optional hardware diagnostic CLI.

| Startup flag | Behaviour |
| --- | --- |
| `--inspect` | Open an isolated read-only test window |
| `--tray` | Start with the window hidden |
| `--live` | Request control with saved profiles |
| `--shortcuts` | Arm configured shortcuts with live control |

## License

[GNU General Public License v3](LICENSE). OpenHub is an independent project. Logitech and the product names belong to their respective owners.
