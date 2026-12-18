<p align="center">
  <img src="assets/banner.png" alt="LegionFlow: Precision cooling. Maximum control." width="100%">
</p>

<p align="center">
  <a href="https://github.com/KGD2417/LegionFlow/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/KGD2417/LegionFlow?color=b2ec34&labelColor=111418"></a>
  <a href="https://github.com/KGD2417/LegionFlow/actions/workflows/build.yml"><img alt="Build" src="https://img.shields.io/github/actions/workflow/status/KGD2417/LegionFlow/build.yml?branch=main&labelColor=111418"></a>
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/license-MIT-b2ec34?labelColor=111418"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-b2ec34?labelColor=111418">
</p>

**LegionFlow** is a free, open-source fan controller for **Lenovo Legion** laptops on Windows. It shows live temperatures and
fan speeds, switches power modes, and lets you draw your own **fan curve**, with an overheat watchdog as a safety net.
It's a single small `.exe` with no installer, no background services and no kernel driver.

> [!NOTE]
> LegionFlow is an unofficial community project and isn't affiliated with or endorsed by Lenovo.

<p align="center">
  <img src="docs/screenshots/control.png" alt="LegionFlow main window" width="92%">
</p>

## Features

- **Live status**: CPU and GPU temperature, both fan speeds (RPM), current power mode and max-fan state.
- **Power modes**: Quiet, Balanced, Performance and Custom, the same modes as <kbd>Fn</kbd>+<kbd>Q</kbd>.
- **Custom fan curve editor**: drag 10 points with the mouse, or use the arrow keys. A live **"Now"** marker shows where
  your laptop is on the curve, and every point explains itself ("At 70 °C: fan level 6 of 10 (medium)").
- **Safe by design**: the editor and the firmware layer both refuse curves below the firmware's safety minimum or curves that
  slow the fans down as it gets hotter.
- **Max fan speed**: one click, for gaming sessions or dust cleaning.
- **Overheat watchdog**: forces full fan speed if the CPU or GPU passes your limit (default 92 °C), then releases at 80 °C.
- **Presets**: Quiet, Default and Cool, as starting points for your own curve.
- **Tray icon**: quick mode switching, and an optional start with Windows (no UAC prompt at every logon).
- **Diagnostics page**: a read-only report of everything the firmware reports, handy for bug reports.

## Download and install

1. Download `LegionFlow-vX.Y.Z-windows.zip` from the [**latest release**](https://github.com/KGD2417/LegionFlow/releases/latest).
2. Extract it anywhere, for example `C:\Tools\LegionFlow`.
3. Run **`LegionFlow.exe`** and accept the administrator (UAC) prompt.

Requirements: Windows 10 or 11 and a Lenovo Legion laptop. LegionFlow uses .NET Framework 4.8, which already ships with Windows,
so there's nothing else to install.

> [!IMPORTANT]
> **Windows SmartScreen** may warn about an "unrecognized app" because the exe isn't code-signed (code-signing certificates are costly for
> free projects). Click **More info → Run anyway**. To check that your download is the official build, compare its hash with
> `SHA256SUMS.txt` in the release:
> ```powershell
> Get-FileHash .\LegionFlow.exe -Algorithm SHA256
> ```
> Every release is built from source on GitHub Actions. See [`.github/workflows/release.yml`](.github/workflows/release.yml).

**Uninstall:** turn off *Start with Windows* in the app, exit it from the tray, then delete the folder and
`%LOCALAPPDATA%\LegionFanController` (settings and log).

## How the fan curve works

<img src="docs/screenshots/how-it-works.png" alt="How the fan curve works" width="420" align="right">

1. **The bottom of the chart is temperature.** Cool is on the left and hot is on the right. Each dot (P1 to P10) is one temperature
   step. If your firmware reports them, the real °C values appear under the dots.
2. **Each dot's height is fan speed at that temperature.** Higher means faster fans (cooler but louder). Lower means quieter
   (but warmer). Level 0 lets the fans stop and 10 is full speed.
3. **The line can only stay flat or rise.** Fans never slow down as it gets hotter. The striped red area is the minimum that
   Lenovo's firmware requires at high temperatures, so you can't make the laptop dangerously quiet.
4. **Apply Curve** switches the laptop to Custom mode and stores the curve **in the laptop's firmware**, so it keeps
   working after you close LegionFlow.

Tip: start from a preset (Quiet for browsing, Default for everyday use, Cool for gaming), then fine-tune the right-hand dots.
Those are the ones that matter under load. Click **How does this work?** in the app for the same guide.

<br clear="right">

## How LegionFlow talks to your laptop

LegionFlow uses **Lenovo's own WMI interface** in `root\WMI`, the same one Lenovo Vantage uses. It doesn't poke the embedded
controller directly or install a driver. That's why it needs administrator rights: Lenovo only lets administrators use these WMI classes.

| What | WMI class / method |
|---|---|
| Temperatures | `LENOVO_GAMEZONE_DATA.GetCPUTemp` / `GetGPUTemp`, falling back to `LENOVO_FAN_METHOD.Fan_GetCurrentSensorTemperature` |
| Fan speeds | `LENOVO_GAMEZONE_DATA.GetFan1Speed` / `GetFan2Speed`, falling back to `LENOVO_FAN_METHOD.Fan_GetCurrentFanSpeed` |
| Power mode | `LENOVO_GAMEZONE_DATA.GetSmartFanMode` / `SetSmartFanMode` (1 Quiet, 2 Balanced, 3 Performance, 255 Custom) |
| Max fan | `LENOVO_FAN_METHOD.Fan_Get_FullSpeed` / `Fan_Set_FullSpeed` |
| Fan curve | `LENOVO_FAN_METHOD.Fan_Set_Table` (64-byte table, 10 levels from 0 to 10), read back with `Fan_Get_Table` |
| Curve temperatures | `LENOVO_FAN_TABLE_DATA` |

Different Legion generations and BIOS versions answer different calls. LegionFlow tries each known source, keeps the first one that
gives sane values and logs which one it picked. If a read fails it rechecks later and never guesses a value.

**Safety rules in the code** (`src/Core`):
- Every curve is validated (`FanCurve.Validate`) before it reaches the firmware. Invalid curves are never sent.
- Every write is checked by reading the value back. If the BIOS refuses Custom mode, your previous mode is restored and no curve is written.
- The watchdog uses hysteresis (trigger at 92 °C, release at 80 °C) and ignores implausible readings such as 0 °C from a sleeping dGPU.
- On exit, any max-fan that the watchdog switched on is turned off. If the app crashes, the fans stay in their last validated state and the firmware stays in control.

## Compatibility

| Model | Status |
|---|---|
| Legion 5 Pro 16ACH6H (Gen 6, AMD) | ✅ Tested |
| Other Legion 5 / 5 Pro / 7 (Gen 6 and newer) | Should work. Please [report](https://github.com/KGD2417/LegionFlow/issues) with your Diagnostics report |
| IdeaPad / LOQ / non-Legion laptops | Not supported (they lack the Legion WMI interface) |

If your BIOS doesn't support custom fan tables, LegionFlow tells you so. Power modes and max fan still work.

## Troubleshooting

| Problem | Fix |
|---|---|
| "Not running as administrator" | Start LegionFlow again and accept the UAC prompt. |
| Live stats show "–" | Open **Log** and look for lines starting with `CPU temperature:` / `Fan speed:`, then open an issue with them. |
| Settings keep reverting | Lenovo Vantage (Gaming component), Legion Zone or Legion Toolkit is also controlling the fans. LegionFlow warns you about this. Close the other app or turn off its thermal features. |
| "BIOS did not accept Custom mode" | Your BIOS has no custom fan table. A newer BIOS from Lenovo may add one. |
| Curve shows P1–P10 instead of °C | Your firmware doesn't report the per-point temperatures. The curve still works. |

## Build from source

You don't need Visual Studio or a .NET SDK. The build uses the C# compiler that ships with Windows:

```powershell
git clone https://github.com/KGD2417/LegionFlow.git
cd LegionFlow
powershell -ExecutionPolicy Bypass -File build.ps1     # runs the unit tests, then builds bin\LegionFlow.exe
```

`tools/make-assets.ps1` regenerates the icon, banner and screenshots from code. The screenshots use a *simulated* laptop
(`tools/preview/PreviewDevice.cs`), which is compiled only into that preview tool and never into the real app.

```
src/Core/            hardware layer and logic: WMI wrapper, FanCurve, FanService (watchdog), sensor fallback, settings, diagnostics
src/App/             WinForms UI, fully owner-drawn: theme, vector logo, widgets, pages, curve editor, tray, start-with-Windows task
tests/CoreTests.cs   unit tests against a fake device (curve format, safety rules, watchdog, sensor fallback)
tools/               asset/screenshot generator and the simulated laptop used for previews
```

## Contributing

Bug reports and pull requests are welcome. Reports from other Legion models are especially useful: include the text from the
**Diagnostics** page. Please keep the safety rules intact. Any change that writes to the firmware needs a unit test.

## Acknowledgements

The WMI interface was documented by the community, most notably by
[Lenovo Legion Toolkit](https://github.com/BartoszCichecki/LenovoLegionToolkit). LegionFlow is an independent
implementation and contains no code from it.

## License and disclaimer

LegionFlow is released under the [MIT License](LICENSE). It changes how your laptop is cooled. Like any fan-control
software, use it at your own risk: the software comes with no warranty, and the authors aren't liable for damage.
Lenovo and Legion are trademarks of Lenovo. They are used here only to describe compatibility.
