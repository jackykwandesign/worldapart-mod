# 每月商店補貨 9999 (Monthly Shop Restock 9999)

Raises monthly NPC shop restock quantities to 9999 across existing saves and modded items.

[Screenshots](#in-game-screenshots) · [Features](#features) · [Architecture](#architecture--layout) · [Files](#file-structure--purpose) · [Configuration](#configuration) · [Build](#build) · [Install](#install) · [Debug](#debug) · [Release](#release)

![每月商店補貨 9999 (Monthly Shop Restock 9999)](workshop/preview.jpg)

| Field | Value |
| :--- | :--- |
| **Game** | 不問凡塵 (WorldApart) (`WorldApart.exe`) |
| **Steam AppID** | `4209920` |
| **Plugin GUID** | `com.local.buwenfanchen.monthlyrestock9999` |
| **Version** | `1.0.1` |
| **Runtime** | BepInEx 6 (IL2CPP) / `.NET 6.0` |
| **Prerequisites** | BepInEx 6 IL2CPP ([Workshop #3814675406](https://steamcommunity.com/sharedfiles/filedetails/?id=3814675406)) |
| **Steam Workshop** | [Workshop #3855656764](https://steamcommunity.com/sharedfiles/filedetails/?id=3855656764) |

---

## In-Game Screenshots

![Shop Restock Inventory](screenshots/shop-restock.jpg)

---

## Features

- **Monthly Restock Boost:**
  - Raises monthly NPC shop restock counts (`EVERY_MONTH` items) to `9999` (configurable).
  - Applies automatically on the next month rollover in existing saves.
  - Covers items added by other mods dynamically at runtime.
- **Selective Filtering:**
  - Configurable minimum original stock threshold (`MinOriginalCount`) to leave rare low-stock items untouched.
  - Preserves default Spirit Stone (`靈石`) stock levels unless explicitly enabled.

---

## Architecture & Layout

### Component Overview

```mermaid
flowchart LR
    Tables["Game Shop Supply Tables"] --> Restock["MonthlyRestock9999 Plugin"]
    Config["BepInEx Config (.cfg)"] --> Restock
    Restock --> Shop["Monthly NPC Shop Restock Rollover"]
```

---

## File Structure & Purpose

```text
mods/monthly-restock-9999/
├── README.md                              # Developer introduction & workflow reference
├── screenshots/
│   └── shop-restock.jpg                   # Monthly shop restock screenshot
├── mod/                                   # Experimental/future native table_patch assets
│   ├── mod.json                           # Native mod manifest
│   └── tables/
│       └── tbnpcbagrule.patch.json        # Generated static table patch
├── scripts/
│   ├── build.ps1                          # Compiles src/ into workshop/MonthlyRestock9999.dll
│   ├── build_patch.ps1                    # Experimental/future generator for mod/tables/tbnpcbagrule.patch.json
│   ├── install_local.ps1                  # Experimental/future local installer for mod/
│   ├── release.bat                        # Interactive initial Steam Workshop publish wrapper
│   ├── release.ps1                        # Builds, validates workshop/, and publishes via SteamCMD
│   ├── update.bat                         # Interactive Steam Workshop update wrapper (reads .env)
│   └── update.ps1                         # Updates existing Workshop item (-RequireExistingId)
├── src/
│   ├── MonthlyRestock9999.csproj          # .NET 6.0 BepInEx 6 IL2CPP project file
│   └── Plugin.cs                          # Entry point, config bindings, and monthly restock patches
└── workshop/
    ├── MonthlyRestock9999.dll             # Compiled plugin binary distributed via Workshop
    ├── common.ps1                         # Locates WorldApart.exe via Steam appmanifest_4209920.acf
    ├── install.ps1                        # Copies DLL to <GameDir>\BepInEx\plugins\MonthlyRestock9999\
    ├── uninstall.ps1                      # Removes installed DLL, empty plugin folder, and .cfg file
    ├── 安裝.bat                           # UTF-8 batch launcher for install.ps1
    ├── 卸載.bat                           # UTF-8 batch launcher for uninstall.ps1
    ├── preview.jpg                        # 16:9 Traditional Chinese Workshop cover (< 1 MB)
    ├── workshop_description.txt           # Traditional Chinese Steam Workshop description
    └── 使用說明.txt                       # Traditional Chinese offline subscriber guide
```

---

## Configuration

Auto-generated on first launch at `<GameDir>\BepInEx\config\com.local.buwenfanchen.monthlyrestock9999.cfg`:

| Section | Key | Type | Default | Description / Range |
| :--- | :--- | :--- | :--- | :--- |
| `General` | `TargetCount` | `int` | `9999` | Target monthly restock quantity for NPC shop items. |
| `General` | `MinOriginalCount` | `int` | `1` | Only boost items whose original restock quantity is `>=` this value. |
| `General` | `IncludeSpiritStones` | `bool` | `false` | Whether to also modify Spirit Stones (`靈石`). |

---

## Build

Compiles `src/` into `workshop\MonthlyRestock9999.dll` (auto-uses `.NET 6+ SDK` or Windows `csc.exe` fallback):

```powershell
# Default build (auto-detects Steam game folder)
powershell -NoProfile -ExecutionPolicy Bypass -File mods\monthly-restock-9999\scripts\build.ps1

# Explicit game directory
powershell -NoProfile -ExecutionPolicy Bypass -File mods\monthly-restock-9999\scripts\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\A1"
```

---

## Install

Close `WorldApart.exe` before installing or uninstalling:

```bat
REM Install to <GameDir>\BepInEx\plugins\MonthlyRestock9999\
mods\monthly-restock-9999\workshop\安裝.bat

REM Uninstall plugin DLL and .cfg
mods\monthly-restock-9999\workshop\卸載.bat
```

- **Manual install:** Copy `workshop\MonthlyRestock9999.dll` to `<GameDir>\BepInEx\plugins\MonthlyRestock9999\`.

---

## Debug

- **Logs:** `<GameDir>\BepInEx\LogOutput.log` (plugin) and `%USERPROFILE%\AppData\LocalLow\Nuverse\WorldApart\Player.log` (Unity).

**Verification Checklist:**
- [ ] `Monthly Shop Restock 9999 v1.0.1 loaded (...)` appears in `LogOutput.log`.
- [ ] Zero `[Error]` entries mentioning `monthlyrestock9999` or `MonthlyRestock9999`.
- [ ] Advancing one month in-game restocks NPC shop items to `TargetCount`.

---

## Release

Requires SteamCMD; cover (`workshop\preview.jpg`) and description (`workshop\workshop_description.txt`) are picked up automatically:

```bat
REM Initial publish (writes git-ignored .env and workshop.vdf; default visibility 2 = Hidden)
mods\monthly-restock-9999\scripts\release.bat

REM Update existing Workshop item (reads .env, enforces existing publishedfileid)
mods\monthly-restock-9999\scripts\update.bat
```

- Switch visibility from `2` (Hidden) to `0` (Public) after verifying the Workshop install flow.
