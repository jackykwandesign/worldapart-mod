# 批量快捷交易 (Batch Trade)

Batch quantity controls and quick-trade shortcuts for NPC store and trade panels.

[Screenshots](#in-game-screenshots) · [Features](#features) · [Architecture](#architecture--layout) · [Files](#file-structure--purpose) · [Configuration](#configuration) · [Build](#build) · [Install](#install) · [Debug](#debug) · [Release](#release)

![批量快捷交易 (Batch Trade)](workshop/preview.jpg)

| Field | Value |
| :--- | :--- |
| **Game** | 不問凡塵 (WorldApart) (`WorldApart.exe`) |
| **Steam AppID** | `4209920` |
| **Plugin GUID** | `com.local.buwenfanchen.batchtrade` |
| **Version** | `1.0.0` |
| **Runtime** | BepInEx 6 (IL2CPP) / `.NET 6.0` |
| **Prerequisites** | BepInEx 6 IL2CPP ([Workshop #3814675406](https://steamcommunity.com/sharedfiles/filedetails/?id=3814675406)) |
| **Steam Workshop** | [Workshop #3855900957](https://steamcommunity.com/sharedfiles/filedetails/?id=3855900957) |

---

## In-Game Screenshots

![Batch Quantity Popup](screenshots/quantity-popup.jpg)

---

## Features

- **Quantity Popup Batch Controls:**
  - Adjust trade quantities with dedicated `-10`, `-5`, `+5`, and `+10` buttons alongside `-` / `+` and min / max controls.
  - Hold `Shift` or `Ctrl` while clicking or holding `-` / `+` to step by `5` or `10` (configurable).
  - Live-updates the trade price preview on every adjustment.
- **Direct-to-Cart Quick Trade:**
  - `Shift + Click` or `Ctrl + Click` items in the trade panel to move batches directly into or out of the cart without opening the quantity popup.
  - Supports buying, selling, and removing cart items (or restrict to store buying via config).
  - Preserves vanilla trade confirmation (`確認`) and item lock checks.

---

## Architecture & Layout

### Component Overview

```mermaid
flowchart LR
    Popup["Quantity Popup"] --> Batch["Batch Buttons & Shift/Ctrl Steps"]
    Trade["NPC Trade Panel"] --> Quick["Shift/Ctrl + Click Quick Trade"]
    Batch --> Cart["Trade Cart & Price Preview"]
    Quick --> Cart
```

### UI Layout Wireframe

```text
+-------------------------------------------------------------------+
| Quantity Popup                                                    |
|                                                                   |
|   [<<]  [-10]  [-5]  [-]     1     [+]  [+5]  [+10]  [>>]         |
|                                                                   |
|                         [ 取消 ]  [ 確認 ]                         |
+-------------------------------------------------------------------+
```

---

## File Structure & Purpose

```text
mods/batch-trade/
├── README.md                              # Developer introduction & workflow reference
├── screenshots/
│   └── quantity-popup.jpg                 # Batch quantity popup screenshot
├── scripts/
│   ├── build.ps1                          # Compiles src/ into workshop/BatchTrade.dll
│   ├── release.bat                        # Interactive initial Steam Workshop publish wrapper
│   ├── release.ps1                        # Builds, validates workshop/, and publishes via SteamCMD
│   ├── update.bat                         # Interactive Steam Workshop update wrapper (reads .env)
│   └── update.ps1                         # Updates existing Workshop item (-RequireExistingId)
├── src/
│   ├── BatchTrade.csproj                  # .NET 6.0 BepInEx 6 IL2CPP project file
│   └── Plugin.cs                          # Entry point, config bindings, batch UI, and quick-trade patches
└── workshop/
    ├── BatchTrade.dll                     # Compiled plugin binary distributed via Workshop
    ├── common.ps1                         # Locates WorldApart.exe via Steam appmanifest_4209920.acf
    ├── install.ps1                        # Copies DLL to <GameDir>\BepInEx\plugins\BatchTrade\
    ├── uninstall.ps1                      # Removes installed DLL, empty plugin folder, and .cfg file
    ├── 安裝.bat                           # UTF-8 batch launcher for install.ps1
    ├── 卸載.bat                           # UTF-8 batch launcher for uninstall.ps1
    ├── preview.jpg                        # 16:9 Traditional Chinese Workshop cover (< 1 MB)
    ├── workshop_description.txt           # Traditional Chinese Steam Workshop description
    └── 使用說明.txt                       # Traditional Chinese offline subscriber guide
```

---

## Configuration

Auto-generated on first launch at `<GameDir>\BepInEx\config\com.local.buwenfanchen.batchtrade.cfg`:

| Section | Key | Type | Default | Description / Range |
| :--- | :--- | :--- | :--- | :--- |
| `General` | `ShiftStep` | `int` | `5` | Step size for `Shift` modifier and `-5` / `+5` buttons (min `1`; updates button labels). |
| `General` | `CtrlStep` | `int` | `10` | Step size for `Ctrl` modifier and `-10` / `+10` buttons (min `1`; takes priority over `Shift`). |
| `WindowBatchTrade` | `EnableWindowModifierKeys` | `bool` | `true` | Enable `Shift` / `Ctrl` modifier steps on the original `-` / `+` buttons. |
| `WindowBatchTrade` | `EnableBatchButtons` | `bool` | `true` | Display `-10`, `-5`, `+5`, `+10` batch buttons in the quantity popup. |
| `QuickTrade` | `EnableQuickTrade` | `bool` | `true` | Enable `Shift` / `Ctrl + Click` direct-to-cart trading in the trade panel. |
| `QuickTrade` | `QuickTradeStoreBuyOnly` | `bool` | `false` | `false` applies to buying, selling, and cart removal; `true` restricts quick trade to store buying. |

---

## Build

Compiles `src/` into `workshop\BatchTrade.dll` (auto-uses `.NET 6+ SDK` or Windows `csc.exe` fallback):

```powershell
# Default build (auto-detects Steam game folder)
powershell -NoProfile -ExecutionPolicy Bypass -File mods\batch-trade\scripts\build.ps1

# Explicit game directory
powershell -NoProfile -ExecutionPolicy Bypass -File mods\batch-trade\scripts\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\A1"
```

---

## Install

Close `WorldApart.exe` before installing or uninstalling:

```bat
REM Install to <GameDir>\BepInEx\plugins\BatchTrade\
mods\batch-trade\workshop\安裝.bat

REM Uninstall plugin DLL and .cfg
mods\batch-trade\workshop\卸載.bat
```

- **Manual install:** Copy `workshop\BatchTrade.dll` to `<GameDir>\BepInEx\plugins\BatchTrade\`.

---

## Debug

- **Logs:** `<GameDir>\BepInEx\LogOutput.log` (plugin) and `%USERPROFILE%\AppData\LocalLow\Nuverse\WorldApart\Player.log` (Unity).

**Verification Checklist:**
- [ ] `Batch Trade v1.0.0 loaded (...)` appears in `LogOutput.log`.
- [ ] Zero `[Error]` entries mentioning `batchtrade` or `BatchTrade`.
- [ ] Quantity popup shows `-10`, `-5`, `+5`, `+10` buttons and updates price preview.
- [ ] `Shift + Click` / `Ctrl + Click` moves items directly to the trade cart.

---

## Release

Requires SteamCMD; cover (`workshop\preview.jpg`) and description (`workshop\workshop_description.txt`) are picked up automatically:

```bat
REM Initial publish (writes git-ignored .env and workshop.vdf; default visibility 2 = Hidden)
mods\batch-trade\scripts\release.bat

REM Update existing Workshop item (reads .env, enforces existing publishedfileid)
mods\batch-trade\scripts\update.bat
```

- Switch visibility from `2` (Hidden) to `0` (Public) after verifying the Workshop install flow.
