# Monthly Shop Restock 9999 (不問凡塵 / WorldApart)

- **Steam Workshop:** https://steamcommunity.com/sharedfiles/filedetails/?id=3855656764

BepInEx 6 (IL2CPP) mod for **不問凡塵 (WorldApart)** (`AppID: 4209920`) that raises monthly shop restock quantities (`EVERY_MONTH` items in `TbNpcBagRule`) up to `9999` (configurable via BepInEx config, skipping Spirit Stones `itemId == 50000` by default).

## Why BepInEx 6 IL2CPP (and `table_patch` Status)

- **Dynamic & Mod-Compatible:** Hooks `Game.ConfigManager.PublishTables`, `LubanDatas.data.NpcBagRule.GetPreparedSupply`, and `LubanDatas.NpcSupplyItem.get_count` at runtime, so it works on existing saves and also applies to modded NPCs/items added by other mods without regenerating static JSON tables.
- **Note on Native `table_patch` (`mod/` folder — may work one day):**
  *WorldApart* includes an experimental `table_patch` backend (`Game.Mod.ModTablePatcher` / `ModConfigOverlay`) in `GameAssembly.dll`, and this repo preserves the generated patch in `mod/tables/tbnpcbagrule.patch.json` + `scripts/build_patch.ps1`.
  However, in the current game build, toggling a mod in the in-game **模組 (Mods)** UI (`UgcCinePanel.ToggleMod`) only updates `MOD_DISABLED_PACKAGES_V1` and **never adds `table_patch` units to `MOD_ENABLED_ENTRIES_V2`**, which `ModRegistry.ActiveUnits(ModUnitType.TablePatch)` requires. As a result, native `table_patch` mods do not activate for Workshop subscribers today, though **`table_patch` may work one day** if the developers wire `table_patch` activation into the Mods UI in a future update.

---

## Project Structure

```text
monthly-restock-9999/
├── src/
│   ├── MonthlyRestock9999.csproj   # .NET 6 BepInEx 6 IL2CPP project
│   └── Plugin.cs                   # Harmony hooks & config (TargetCount, MinOriginalCount, IncludeSpiritStones)
├── workshop/                       # Ready-to-upload Steam Workshop content folder
│   ├── MonthlyRestock9999.dll      # Compiled plugin
│   ├── common.ps1                  # Steam AppID 4209920 game folder locator
│   ├── install.ps1 / 安裝.bat      # Copies DLL to <GameDir>\BepInEx\plugins\MonthlyRestock9999\
│   ├── uninstall.ps1 / 卸載.bat    # Removes DLL and config
│   ├── preview.jpg                 # Steam Workshop cover image (16:9, < 1 MB)
│   ├── workshop_description.txt    # Steam Workshop page description (auto-synced into workshop.vdf)
│   └── 使用說明.txt                # Subscriber instructions
├── scripts/
│   ├── build.ps1                   # Builds MonthlyRestock9999.dll (uses dotnet SDK or Windows csc.exe fallback)
│   ├── release.ps1 / release.bat   # Initial publish (or update) to Steam Workshop via SteamCMD
│   ├── update.ps1 / update.bat     # Safe update-only script (requires existing publishedfileid; never creates a duplicate)
│   ├── build_patch.ps1             # (Legacy/future) Generates mod/tables/tbnpcbagrule.patch.json from game bundle
│   └── install_local.ps1           # (Legacy/future) Installs mod/ to LocalLow\Nuverse\WorldApart\Mods\
├── mod/                            # (Experimental/future) Native table_patch JSON manifest & patch
│   ├── mod.json
│   └── tables/tbnpcbagrule.patch.json
└── README.md
```

---

## Installation

Requires **BepInEx 6 (IL2CPP)** installed in your **不問凡塵 (WorldApart)** game directory.

1. Close the game (`WorldApart.exe`).
2. Run `workshop\安裝.bat` (or copy `workshop\MonthlyRestock9999.dll` into `<GameDir>\BepInEx\plugins\MonthlyRestock9999\`).
3. Launch the game. Monthly shop restocks will apply on the next month rollover.

To uninstall, close the game and run `workshop\卸載.bat`.

## Configuration

After launching once, close the game and edit `<GameDir>\BepInEx\config\com.local.buwenfanchen.monthlyrestock9999.cfg`:

| Section | Key | Default | Description |
| :--- | :--- | :--- | :--- |
| `General` | `TargetCount` | `9999` | Target monthly restock quantity for NPC/shop items. |
| `General` | `MinOriginalCount` | `1` | Only boost items whose original restock quantity is `>=` this value (e.g. set to `5` to leave `1`/month uniques unchanged). |
| `General` | `IncludeSpiritStones` | `false` | Whether to also modify Spirit Stones (`itemId == 50000`, which already restock `100000`/`200000`). |

## Build from Source

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\A1"
```

Uses `.NET 6+ SDK` if installed, or automatically falls back to Windows `csc.exe` referencing the game's `dotnet\` and `BepInEx\` assemblies.

## Release & Update on Steam Workshop

Requires [SteamCMD](https://developer.valvesoftware.com/wiki/SteamCMD). Cover image (`workshop\preview.jpg`) and description (`workshop\workshop_description.txt`) are loaded automatically.

- **First publish:** Double-click `scripts\release.bat` or run:
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\release.ps1 -SteamUser "<steam_username>" -ChangeNote "Initial release v1.0.0" -Visibility 2
  ```
  After a successful release, non-sensitive defaults (`APP_ID`, `PUBLISHED_FILE_ID`, `STEAMCMD_PATH`, `GAME_DIR`, `VISIBILITY`, `PREVIEW_FILE`) are saved to a local git-ignored `.env`.
- **Update existing mod (safe — never creates a new Workshop item):** Double-click `scripts\update.bat` or run:
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\update.ps1 -SteamUser "<steam_username>" -ChangeNote "v1.0.1: ..."
  ```
  `update.bat` and `update.ps1` automatically prefill defaults from `.env` (or `workshop.vdf`) and require a valid non-zero `publishedfileid`. Use `-Visibility 0` for Public, `1` for Friends, or `2` for Hidden.
