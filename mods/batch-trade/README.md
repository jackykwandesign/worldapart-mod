# Batch Trade (不問凡塵 / WorldApart)

- **Steam Workshop:** https://steamcommunity.com/sharedfiles/filedetails/?id=3855900957

BepInEx 6 (IL2CPP) mod for **不問凡塵 (WorldApart)** (`AppID: 4209920`) that streamlines NPC store and trade quantity adjustments with native-style batch buttons, `Shift`/`Ctrl` modifier hotkeys, and direct-to-cart quick trading.

## Features

1. **Window Batch Trade (`Game.ItemUseCntPanel`)**
   - **Modifier Hotkeys on `+` / `-`:** `Shift + Click` adds/subtracts `5` (`ShiftStep`), `Ctrl + Click` adds/subtracts `10` (`CtrlStep`), with hold-to-repeat support.
   - **Native-Style Responsive Row:** Hides the redundant `數量` label and replaces the row with a centered `HorizontalLayoutGroup` cloning the game's `UIButton` styling:
     ```text
     [<<] [-10] [-5] [-]   1   [+] [+5] [+10] [>>]
     ```
     All six buttons share a single `AdjustCount(panel, delta)` helper that clamps strictly to `[1, maxCount]` and live-updates the deal price preview.
2. **Quick Trade (`Game.NpcDealPanel`)**
   - **Direct-to-Cart Hotkeys:** `Shift + Click` (`5`) or `Ctrl + Click` (`10`) on an item in the trade panel bypasses the quantity popup completely and moves items directly into the cart.
   - **Edge-Case Clamping:** If fewer items remain than the step (e.g. `2` left when pressing `Shift+Click` or `Ctrl+Click`), only the existing `2` items are moved. If only `1` item remains, the quantity popup is always skipped whether a hotkey is held or not.
   - **Original Restrictions & Confirmation Intact:** Equipped-artifact and reputation/scriptorium lock checks still run via vanilla toasts, and you still click the original **確認 (`Space`)** button to finalize the trade.

---

## Project Structure

```text
batch-trade/
├── src/
│   ├── BatchTrade.csproj           # .NET 6 BepInEx 6 IL2CPP project
│   └── Plugin.cs                   # HarmonyX patches, native UIButton cloner, config
├── workshop/                       # Ready-to-upload Steam Workshop content folder
│   ├── BatchTrade.dll              # Compiled plugin
│   ├── common.ps1                  # Steam AppID 4209920 game folder locator
│   ├── install.ps1 / 安裝.bat      # Copies DLL to <GameDir>\BepInEx\plugins\BatchTrade\
│   ├── uninstall.ps1 / 卸載.bat    # Removes DLL and config
│   ├── preview.jpg                 # Steam Workshop cover image (16:9, < 1 MB)
│   ├── workshop_description.txt    # Steam Workshop page description
│   └── 使用說明.txt                # Subscriber instructions
├── scripts/
│   ├── build.ps1                   # Builds BatchTrade.dll (dotnet SDK or csc.exe fallback)
│   ├── release.ps1 / release.bat   # Initial publish to Steam Workshop via SteamCMD
│   └── update.ps1 / update.bat     # Safe update-only script (requires existing publishedfileid)
└── README.md
```

---

## Installation

Requires **BepInEx 6 (IL2CPP)** installed in your **不問凡塵 (WorldApart)** game directory.

1. Close the game (`WorldApart.exe`).
2. Run `workshop\安裝.bat` (or copy `workshop\BatchTrade.dll` into `<GameDir>\BepInEx\plugins\BatchTrade\`).
3. Launch the game.

To uninstall, close the game and run `workshop\卸載.bat`.

## Configuration

After launching once, close the game and edit `<GameDir>\BepInEx\config\com.local.buwenfanchen.batchtrade.cfg`:

| Section | Key | Default | Description |
| :--- | :--- | :--- | :--- |
| `General` | `ShiftStep` | `5` | Quantity added/subtracted per click for `Shift` hotkey and `-5` / `+5` buttons (min `1`; button labels update automatically). |
| `General` | `CtrlStep` | `10` | Quantity added/subtracted per click for `Ctrl` hotkey and `-10` / `+10` buttons (min `1`; takes precedence if both `Ctrl` and `Shift` are held). |
| `WindowBatchTrade` | `EnableWindowModifierKeys` | `true` | Enable `Shift`/`Ctrl` modifiers on the original `+` / `-` buttons. |
| `WindowBatchTrade` | `EnableBatchButtons` | `true` | Replace the quantity row with centered `-10`, `-5`, `+5`, `+10` buttons. |
| `QuickTrade` | `EnableQuickTrade` | `true` | Enable `Shift`/`Ctrl + Click` direct-to-cart bypass in `NpcDealPanel`. |
| `QuickTrade` | `QuickTradeStoreBuyOnly` | `false` | `false` enables quick trade for buying, selling, and removing cart items; `true` restricts it to buying from NPC stores. |

## Build from Source

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\A1"
```

Uses `.NET 6+ SDK` if installed, or automatically falls back to Windows `csc.exe` (sanitizing `UnityEngine.CoreModule.dll`'s self-referencing interop metadata into git-ignored `src\obj\csc-refs\` at compile time).

## Release & Update on Steam Workshop

Add a cover image (`workshop\preview.jpg`, under 1 MB), then:

- **First publish:** Double-click `scripts\release.bat` or run `scripts\release.ps1`.
- **Update existing mod:** Double-click `scripts\update.bat` or run `scripts\update.ps1`.
