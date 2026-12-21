# LegionLights

Developed by [Dr. Msallam Alhamada](https://github.com/lifesavcer) with help from OpenAI Codex.

**[Download 2.4.0 for Windows x64](https://github.com/lifesavcer/LegionLights/raw/refs/heads/main/downloads/LegionLights-2.4.0-win-x64.zip)** · [العربية](README.ar.md) · [Report an issue](https://github.com/lifesavcer/LegionLights/issues)

Make the four RGB zones on a **Lenovo Legion 5 16IRX9** follow your music, voice or typing. Preview 12 effects on the keyboard, then save the one you like. One portable app includes English and Arabic.

![English effect gallery showing the four keyboard zones, audio sync and microphone controls](docs/gallery-en.png)

## Check compatibility

- **Windows x64** with .NET Framework 4.8 and the four-zone RGB keyboard. Some laptops with the same model name have different keyboards.
- **Hardware match** — USB `048D:C994`, interface `MI_00`, collection `COL03`, HID usage `FF89:00CC`, 33-byte feature report. The controller checks all of these before writing. White-only, 24-zone and per-key keyboards are unsupported.
- LegionLights is an independent community project. It sends lighting commands without flashing firmware or changing power plans.

## Get started

1. Extract the release ZIP to a writable folder. Close other keyboard lighting controllers to avoid competing updates.
2. Run **LegionLights.exe**. Look for the **L** icon near the clock, including under hidden icons. The app is unsigned and runs without an installer or automatic startup. You can also [build it yourself](#build-and-test).
3. Click **L** or press **Ctrl + Alt + L**. Pick a tile to preview it immediately. Select **Apply & save** to keep it. **Esc** restores the previous lighting.
4. To change the language, click **العربية** or **English** in the gallery, or press **Ctrl + G**. The language changes immediately and stays selected even if you cancel the preview.

Right-click **L** for brightness, download indicators, word highlighting, reconnection and exit. In the gallery, use the arrow keys to browse, **Space** to tour the first eight effects, **Home** for power colors and **Enter** to save.

## Try audio sync

Plug in the charger, choose **Audio sync**, then play music or a video. The left and right zones follow stereo levels. With multiple active outputs, each side follows its loudest channel. Mono playback lights both sides.

The microphone effect starts **off**. To add your voice, select a pattern while another app is using an unmuted microphone.

| Pattern | What you see |
| --- | --- |
| Center pulse | The middle lights first, followed by the outer zones. |
| Traveling wave | A pulse moves from left to right with an 85 ms delay per zone. |
| Level meter | The bar fills from green to red as input gets louder. |

Select **Off** to keep playback lighting alone. On battery or when Windows cannot confirm external power, audio metering pauses and power colors return. Plugging in resumes the saved effect.

## Other ways to use the lights

| Mode | Behavior |
| --- | --- |
| Animation | Aurora, Ocean waves, Embers, Starlight, Meteor, Red scanner, Rainbow and Breathe offer three speeds. |
| Typing | Typing heat warms frequently used zones. Single zone lights only the region you press. |
| CPU load | More zones light up as overall processor use rises. |
| Power colors | Blue on battery or power saver, red for recognized high-performance plans, pale blue otherwise. |
| Word highlighting | Select a word and press **Ctrl + Alt + K**. Up to 20 letters light their zones in order. The optional screen overlay shows individual keys for Arabic, English and German layouts. |
| Downloads | Enable a pulse for active browser downloads or high incoming traffic. These indicators start off. Streaming can also trigger the traffic indicator. |

## Privacy

LegionLights works locally with no account, telemetry or uploads.

- Windows raw keyboard events drive zone pulses. The app keeps short-lived timing and brightness values in memory and does not log typed text.
- The word shortcut requests selected text from the foreground app. It skips controls marked as password fields. Only the explicit clipboard command reads copied text. Avoid highlighting private words while sharing your screen.
- Audio effects read Windows peak levels and session state. The app never starts a recording or stores audio. An in-app mute can leave the Windows capture session active. Use the Windows device mute or turn the effect off to stop the response.
- Browser download detection checks temporary file names, sizes and timestamps in Downloads without opening the files. Traffic detection reads network adapter byte counters.
- The app writes `language.txt`, `preferences.txt` and `health.txt` beside the executable for language, settings and controller status.

## Troubleshooting

| Symptom | First check |
| --- | --- |
| Gallery opens but keys stay dark | Check `RGB=` in `health.txt`. If it says `no matching lights`, compare the hardware IDs above. Otherwise close competing lighting apps and choose **Reconnect keyboard** from the tray. |
| Sound has no effect | Confirm AC power, an unmuted output and **Audio sync**. Allow about five seconds after switching audio devices. |
| A shortcut does nothing | Use the tray icon for the gallery. If an app cannot expose selected text, copy the word and choose **Light up the copied word** from the tray menu. |
| Preferences reset | Extract the ZIP before launching and use a folder where your account can write. |

## Build and test

Open Windows PowerShell in the repository root or the release package’s `src` directory. With the .NET Framework 4.8 desktop components installed, run

```powershell
.\Build.ps1
```

The script compiles `LegionLights.exe` and `Checks.exe` and runs checks without starting the lighting controller. For an optional live playback check, plug in the charger, play audio and run `.\Checks.exe --meters`. This check sends no lighting commands.

## Contributing

[Open an issue](https://github.com/lifesavcer/LegionLights/issues) with your laptop model, keyboard type, Windows version, selected effect, power source and steps to reproduce. Include the `RGB=` status if relevant. Leave out serial numbers, full device paths, private files and recordings. For changes to the effect logic, include a repeatable check in `Checks.cs`.

## References and license

The [four-zone driver](https://github.com/4JX/L5P-Keyboard-RGB/blob/v0.20.8/driver/src/lib.rs) documents the lighting report layout. The effects draw inspiration from [QMK lighting](https://docs.qmk.fm/features/rgblight), [QMK reactive modes](https://docs.qmk.fm/features/rgb_matrix), [Legion community effects](https://github.com/KnightroParth/legion-keyboard-custom), [WLED](https://kno.wled.ge/features/effects/) and [Audacity’s meters](https://manual.audacityteam.org/man/meter_toolbar.html).

Windows API references include [HID feature reports](https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/hidsdi/nf-hidsdi-hidd_setfeature), [power status](https://learn.microsoft.com/en-us/windows/win32/api/winbase/ns-winbase-system_power_status), [power plans](https://learn.microsoft.com/en-us/windows/win32/api/powersetting/nf-powersetting-powergetactivescheme), [text selection](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.textpattern.getselection?view=netframework-4.8.1), [audio endpoints](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-immdeviceenumerator-enumaudioendpoints), [channel peaks](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nf-endpointvolume-iaudiometerinformation-getchannelspeakvalues), [session state](https://learn.microsoft.com/en-us/windows/win32/api/audiosessiontypes/ne-audiosessiontypes-audiosessionstate), [device mute](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nf-endpointvolume-iaudioendpointvolume-getmute) and [peak meters](https://learn.microsoft.com/en-us/windows/win32/coreaudio/peak-meters).

[GNU General Public License v3.0 only](LICENSE) · `GPL-3.0-only`
