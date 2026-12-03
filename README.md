# Gaming Rig & Office Controller

This started as a home project to explore how to centrally manage the devices connected to my PC for sound, lighting, and multiple gaming scenarios.

The idea is simple: **how can I swap between multiple monitors and sound environments with the fewest apps clicked and opened?** Instead of juggling Windows display settings, audio device menus, and separate vendor apps every time I switch from desk work to sim racing or couch/TV gaming, this takes a simple, single-click approach to bring everything into one place.

If you have a sim rig, it also enables **Galactic Racer** controller/wheel mapping and **bass shaker** routing and tuning alongside your regular racing setup.

Built directly against .NET Framework 4.x (`csc.exe`) and the Android SDK without heavy IDE solutions or external package managers.

---

## Screenshots

### Desktop Controller
![Gaming Rig Controller Desktop UI](docs/desktop-controller.png)

### Galactic Racer — Cockpit Wheel HUD
![Galactic Racer Cockpit Wheel HUD](docs/galactic-hud.png)

---

## Features

### Desktop Controller (`src/`)
- **Display & Rig Profiles** (`DisplayManager.cs`): One-click switching between **Main Screen ONLY**, **F1 Rig**, and **Galactic** profiles with saved monitor layout snapshots.
- **Audio & Bass Shaker Routing** (`AudioManager.cs`): Switches default speakers, microphones, and bass shaker devices by pattern matching, with support for toggling Stereo / Dolby Atmos endpoint properties.
- **Smart Lighting & Live RGB Sync** (`NanoleafClient.cs`, `OpenRgbClient.cs`, `PcRgbManager.cs`, `LightingSyncService.cs`):
  - Pair and control Nanoleaf panels over LAN (scenes, power, brightness).
  - Connect to OpenRGB (`127.0.0.1:6742`) and sync PC RGB lighting with Nanoleaf panels.
  - Includes batch scripts to stop competing vendor RGB services or restore them.
- **Samsung TV Control** (`SamsungTvClient.cs`): Local LAN WebSocket control, Wake-on-LAN power-on, HDMI source cycling, and optional SmartThings cloud integration.
- **Arcade Wheel Bridge & HUD** (`ArcadeWheelBridge.cs`, `GalacticWheelHudForm.cs`): Maps steering wheels (with presets for **Formula V2.5** and **CSL GT3**) to virtual controller inputs with configurable sensitivity, anti-deadzone, pedal inversion, shaker gain, and a live HUD overlay.
- **Stream Deck & Macro Pad** (`StreamDeckBridge.cs`, `StreamDeckModeHelper.cs`): Configurable 6-slot macro deck with separate **Main** and **F1** mode sets, physical Stream Deck sync, and helper executables (`StreamDeck_MainMode.exe`, `StreamDeck_F1Mode.exe`).
- **Sim App & Media Launcher** (`HardwareAndProcessManager.cs`, `MediaManager.cs`): Auto-manages SimHub, Fanatec UI, CrewChief, Steam game launches, and media/YouTube shortcuts.
- **Local HTTP API** (`WebhookPort`, default `17500`): Exposes endpoints (e.g., `/status`, `/profile/main`, `/profile/f1`, `/profile/galactic`, `/audio/toggle`, `/nanoleaf/syncpc/toggle`, `/hud/wheel`) for local scripts, Stream Deck, and the tablet/Android UI.

### Web & Tablet Cockpit (`web/`)
- Dark-themed Progressive Web App (`index.html`, `manifest.json`, `sw.js`) served over LAN for controlling profiles, audio, lighting, TV, and button-box macros from a phone or tablet.

### Android Companion App (`android/`)
- Lightweight native Android WebView wrapper (`MainActivity.java`, `PowerReceiver.java`) that hosts the Cockpit HUD on a dedicated tablet or phone, supports configurable server host (`<PC_IP>:17500`), and manages screen wake/sleep behavior on power events.

### DialPad Studio (`DialPadStudio/`)
- Standalone Windows tray utility for configuring a **12-key + 4-dial** macropad with per-process profile auto-switching, Core Audio volume/device actions, and custom key/input bindings.

---

## Project Structure

```text
├── src/                        # Main Windows Forms controller & local HTTP server (C#)
├── web/                        # LAN Cockpit PWA (HTML/CSS/JS + wheel assets)
├── android/                    # Android WebView companion app & APK build script
├── DialPadStudio/              # Standalone 12-key + 4-dial macropad configurator (C#)
├── build.ps1                   # Compiles GamingRigController.exe & Stream Deck helpers
├── generate_icons.ps1          # Generates .ico assets from source graphics
├── config.example.json         # Sanitized configuration template
├── Open_Cockpit_HUD.bat        # Launches the controller directly into Wheel HUD mode
├── Make_OpenRGB_Sync_Permanent.bat
├── Stop_Competing_RGB_Services.bat
└── Restore_Vendor_RGB_Services.bat
```

---

## Dependencies & Background Services

### Lightweight Background Service (`GamingRigController.exe`)
`GamingRigController.exe` is designed to run quietly as a **lightweight Windows system-tray app** (`--tray` or `StartWithWindows` / `StartMinimizedToTray` in `config.json`), hosting the local HTTP server on port `17500` so profiles, audio, lighting, and the web/Android cockpit respond instantly without opening extra windows.

### Required / Core Drivers & Tools (Depending on Features Used)
- **[ViGEmBus Driver](https://github.com/nefarius/ViGEmBus)** — **Required** for the **Arcade Wheel Bridge / Galactic Racer** mode (`ArcadeWheelBridge.cs`), which emulates a virtual Xbox 360 controller from your steering wheel and pedals.
- **[OpenRGB](https://openrgb.org/)** — **Required** for PC RGB control and **Nanoleaf Master Sync** (connects to the OpenRGB SDK server on `127.0.0.1:6742`). Running `Make_OpenRGB_Sync_Permanent.bat` (as Administrator) configures `OpenRGB` as an Automatic Windows service and disables competing vendor RGB services (ASUS Armoury Crate, Razer Chroma, Logitech LampArray, Windows Dynamic Lighting) to prevent conflicts.

### Optional Companion Apps
Only needed if you use those specific buttons or auto-launchers (paths are configurable in `config.json`):
- **Fanatec Driver / App** (`Fanatec.exe`) — For Fanatec wheelbases & wheels (e.g., Formula V2.5, CSL GT3).
- **SimHub** (`SimHubWPF.exe`) — Sim racing dashboards and telemetry.
- **CrewChief** (`CrewChiefV4.exe`) — Sim racing spotter/engineer.
- **Elgato Stream Deck** — Optional physical Stream Deck integration (`StreamDeck_MainMode.exe` / `StreamDeck_F1Mode.exe`).
- **Steam / Spotify** — Used for `steam://` game launch buttons and `spotify:` shortcuts.

---

## Getting Started

### 1. Create Your Local Config
Copy `config.example.json` to `config.json` in the project root (ignored by Git):

```powershell
Copy-Item config.example.json config.json
```

Update `config.json` (or use the in-app **Settings** dialogs) with your own device patterns, app paths, Nanoleaf IP/token, Samsung TV IP/MAC/token, and macro buttons.

### 2. Build the Desktop Controller
**Requirements:** Windows 10/11 with .NET Framework 4.x (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) and Windows 10/11 SDK (`Windows.winmd`).

```powershell
.\build.ps1
```

This builds `GamingRigController.exe`, `StreamDeck_MainMode.exe`, and `StreamDeck_F1Mode.exe` in the root folder.

### 3. Build DialPad Studio (Optional)
```powershell
.\DialPadStudio\build.ps1
```

### 4. Build the Android Companion APK (Optional)
**Requirements:** Android SDK (platform `android-35`, build-tools `35.0.0`) and Android Studio JBR (`C:\Program Files\Android\Android Studio\jbr`).

```powershell
.\android\build_apk.ps1
```

This compiles and signs `android\CockpitController.apk` using a locally generated `debug.keystore`. On first launch in the app, tap the host settings to point it to your PC's LAN IP (e.g. `192.168.x.x:17500`).

---

## CLI Flags & Scripts

`GamingRigController.exe` supports the following command-line flags:

| Flag | Action |
| :--- | :--- |
| `--tray` | Start minimized to the system tray |
| `--hud` / `--wheel-hud` | Open the Galactic Wheel HUD overlay |
| `--profile-main` | Switch to the Main profile |
| `--profile-f1` | Switch to the F1 Rig profile |
| `--profile-galactic` | Switch to the Galactic profile |
| `--toggle-profile` | Toggle active profile |
| `--toggle-audio` | Toggle audio output device |
| `--self-test` | Run internal self-test and exit |
| `--exit` | Exit a running instance |

Helper batch scripts in the root directory:
- **`Open_Cockpit_HUD.bat`** — Launches `GamingRigController.exe --hud`.
- **`Stop_Competing_RGB_Services.bat`** / **`Restore_Vendor_RGB_Services.bat`** — Temporarily stops or restores vendor RGB services so OpenRGB can control hardware cleanly.
- **`Make_OpenRGB_Sync_Permanent.bat`** — Configures OpenRGB sync persistence and triggers a lighting rescan.

---

## Support & Feedback

This is shared as-is from a personal home setup—no formal support is offered, though feedback, ideas, and issues are always welcome and adjustments may be made over time.

---

## License

This project is open source and available under the [MIT License](LICENSE).
