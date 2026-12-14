# 全境尋才・天賦檢索 (NPC Talent Search)

Standalone `尋才` panel to search all living NPCs by town & talents.

[Screenshots](#in-game-screenshots) · [Features](#features) · [Architecture](#architecture--layout) · [Files](#file-structure--purpose) · [Configuration](#configuration) · [Build](#build) · [Install](#install) · [Debug](#debug) · [Release](#release)

![全境尋才・天賦檢索 (NPC Talent Search)](workshop/preview.jpg)

| Field | Value |
| :--- | :--- |
| **Game** | 不問凡塵 (WorldApart) (`WorldApart.exe`) |
| **Steam AppID** | `4209920` |
| **Plugin GUID** | `com.local.buwenfanchen.npctalentsearch` |
| **Version** | `1.0.0` |
| **Runtime** | BepInEx 6 (IL2CPP) / `.NET 6.0` |
| **Prerequisites** | BepInEx 6 IL2CPP ([Workshop #3814675406](https://steamcommunity.com/sharedfiles/filedetails/?id=3814675406)) |
| **Steam Workshop** | [Workshop #3856297049](https://steamcommunity.com/sharedfiles/filedetails/?id=3856297049) |

---

## In-Game Screenshots

![Talent Filter Popup](screenshots/dashboard-filter.jpg)

![Filtered NPC Results](screenshots/dashboard-filtered.jpg)

---

## Features

- **Entry Points:**
  - Open from the `尋才` tab in the pause menu navbar.
  - Toggle via global hotkey (`F7` by default).
- **NPC Search & Filtering:**
  - Filter NPCs by town (`城鎮篩選`) with live NPC counts per location.
  - Filter NPCs by one or more talents (`天賦篩選`), grouped by quality (`紅` → `金` → `紫` → `藍` → `綠`) and category, with talent keyword search.
  - Match any (OR) or all (`同時符合` / AND) selected talents.
  - Search NPCs by name (`搜尋修士名稱`) across Traditional Chinese, Simplified Chinese, and English.
  - Include or exclude unactivated world NPCs (`含未激活修士`).
  - Reset active filters and sorting in one click (`重置`).
- **Sorting (`排序`):**
  - `修為境界（高→低）` *(default)*: Realm & layer → max talent quality → high-tier talent count → intimacy.
  - `天賦品質（高→低）`: Max talent quality → high-tier talent count → realm & layer → intimacy.
  - `好感度（高→低）`: Intimacy → realm & layer → max talent quality.
- **Card Actions:**
  - **View Details (`詳情`):** Open the NPC detail panel and cycle through all search matches via `上一位` / `下一位`.
  - **Visit (`拜訪`):** Navigate directly to the NPC's location on the map.
  - **Remove Dao Ally (`解除`):** Unbind an existing Dao Ally (`同道`) from the result card.

---

## Architecture & Layout

### Component Overview

```mermaid
flowchart LR
    Entry["Pause Navbar Tab (尋才) / F7 Hotkey"] --> View["TalentSearchTabView (Filters, Popups, Paging)"]
    View --> Index["NpcTalentIndex & SearchQuery"]
    Index --> World["Game Config Tables & Live World NPCs"]
    View --> Cards["Reused Native 同道 Cards (5-Col Grid)"]
    Cards --> Detail["NPC Detail Panel (Circular Paging)"]
    Cards --> Nav["Map Visit Navigation & Ally Confirm"]
```

### UI Layout Wireframe

```text
+---------------------------------------------------------------------------------------------------+
| PausePanel Top Navbar:  ...  |  同道  | [尋才] |  ...                                             |
+---------------------------------------------------------------------------------------------------+
| Tab Root (Full Stretch, Native Parchment Background)                                              |
|  Main Column:                                                                                     |
|   1. Top Navbar Spacer                                                                            |
|   2. Filter Bar:                                                                                  |
|       Row 1: [城鎮：全部 ▼] [天賦篩選 ▼] [☑ 含未激活修士] [搜尋修士名稱…] [排序 ▼] [重置]  N 位    |
|       Row 2 (visible when >= 1 talent selected):                                                  |
|              [☐ 同時符合 (when >= 2)] [紅天賦 ×] [金天賦 ×] ...                                   |
|   3. Card Area:                                                                                   |
|       - Scrollable 5-column Grid of native 同道 cards (`解除` shown only for actual Dao Allies)   |
|       - OR Empty Prompt when no filter is active or 0 matches                                     |
|   4. Pagination Bar (hidden when totalPages <= 1):                                                |
|                              [◀ 上一頁]   第 X / Y 頁（共 N 位）   [下一頁 ▶]                      |
|  Popup Layer (click-outside backdrop to dismiss):                                                 |
|   - Town Popup: "全部城鎮 (N)" + Town rows "(NpcCount)"                                           |
|   - Talent Popup: [關鍵字輸入] [☑ 隱藏無修士天賦] [清空已選]                                       |
|       | [全部品質][紅][金][紫][藍][綠] | [全部分類][戰鬥][技藝][探索][商貿][社交][性格] | Rows   |
|   - Sort Popup: [修為境界（高→低）] [天賦品質（高→低）] [好感度（高→低）]                          |
+---------------------------------------------------------------------------------------------------+
```

---

## File Structure & Purpose

```text
mods/npc-talent-search/
├── README.md                              # Developer introduction & workflow reference
├── screenshots/
│   ├── dashboard-filter.jpg               # Talent filter popup screenshot
│   └── dashboard-filtered.jpg             # Filtered NPC results screenshot
├── scripts/
│   ├── build.bat                          # Interactive wrapper for build.ps1
│   ├── build.ps1                          # Compiles src/ into workshop/NpcTalentSearch.dll
│   ├── release.bat                        # Interactive initial Steam Workshop publish wrapper
│   ├── release.ps1                        # Builds, validates workshop/, and publishes via SteamCMD
│   ├── update.bat                         # Interactive Steam Workshop update wrapper (reads .env)
│   └── update.ps1                         # Updates existing Workshop item (-RequireExistingId)
├── src/
│   ├── NpcTalentSearch.csproj             # .NET 6.0 BepInEx 6 IL2CPP project file
│   ├── Plugin.cs                          # Plugin entry point, config bindings, hotkey runner, tab state
│   ├── Patches.cs                         # Pause navbar, detail-panel paging, and world lookup patches
│   ├── TalentSearchTabView.cs             # 尋才 UI controller, native card pool, popups, paging, card actions
│   ├── NpcTalentIndex.cs                  # Live world NPC/talent indexer, town resolver, filter & sort engine
│   ├── SearchQuery.cs                     # Sort mode enum and active search filter state
│   ├── UiFactory.cs                       # Reusable uGUI / TMP / Scrollbar / Grid layout builders
│   └── Il2CppSafe.cs                      # Safe IL2CPP field readers and multi-locale text search helpers
└── workshop/
    ├── NpcTalentSearch.dll                # Compiled plugin binary distributed via Workshop
    ├── common.ps1                         # Locates WorldApart.exe via Steam appmanifest_4209920.acf
    ├── install.ps1                        # Copies DLL to <GameDir>\BepInEx\plugins\NpcTalentSearch\
    ├── uninstall.ps1                      # Removes installed DLL, empty plugin folder, and .cfg file
    ├── 安裝.bat                           # UTF-8 batch launcher for install.ps1
    ├── 卸載.bat                           # UTF-8 batch launcher for uninstall.ps1
    ├── preview.jpg                        # 16:9 Traditional Chinese Workshop cover (< 1 MB)
    ├── workshop_description.txt           # Traditional Chinese Steam Workshop description
    └── 使用說明.txt                       # Traditional Chinese offline subscriber guide
```

---

## Configuration

Auto-generated on first launch at `<GameDir>\BepInEx\config\com.local.buwenfanchen.npctalentsearch.cfg`:

| Section | Key | Type | Default | Description / Range |
| :--- | :--- | :--- | :--- | :--- |
| `General` | `ToggleHotkey` | `string` | `F7` | Key name to toggle `尋才`, or `None` to disable (invalid values fall back to `F7`). |
| `General` | `PageSize` | `int` | `25` | Cards per page, clamped to `5`–`120` (5-column grid; multiples of 5 recommended). |
| `General` | `DefaultIncludeUnactivated` | `bool` | `true` | Initial checked state of `含未激活修士` on open and after `重置`. |
| `General` | `IncludePreviewOnlyTalents` | `bool` | `false` | When `true`, includes unimplemented preview-only talents in the talent picker. |
| `Debug` | `EnableDebugLayoutLog` | `bool` | `false` | When `true`, logs extracted native card/background layout info once to `LogOutput.log`. |

---

## Build

Compiles `src/` into `workshop\NpcTalentSearch.dll` (auto-uses `.NET 6+ SDK` or Windows `csc.exe` fallback):

```powershell
# Default build (auto-detects Steam game folder)
mods\npc-talent-search\scripts\build.bat

# Explicit game directory or forced csc.exe fallback
powershell -NoProfile -ExecutionPolicy Bypass -File mods\npc-talent-search\scripts\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\A1" -ForceCsc
```

---

## Install

Close `WorldApart.exe` before installing or uninstalling:

```bat
REM Install to <GameDir>\BepInEx\plugins\NpcTalentSearch\
mods\npc-talent-search\workshop\安裝.bat

REM Uninstall plugin DLL and .cfg
mods\npc-talent-search\workshop\卸載.bat
```

- **Manual install:** Copy `workshop\NpcTalentSearch.dll` to `<GameDir>\BepInEx\plugins\NpcTalentSearch\`.

---

## Debug

- **Debug flag (optional):** Set `EnableDebugLayoutLog = true` under `[Debug]` in `<GameDir>\BepInEx\config\com.local.buwenfanchen.npctalentsearch.cfg`.
- **Logs:** `<GameDir>\BepInEx\LogOutput.log` (plugin) and `%USERPROFILE%\AppData\LocalLow\Nuverse\WorldApart\Player.log` (Unity).

**Verification Checklist:**
- [ ] `NPC Talent Search v1.0.0 loaded (...)` appears in `LogOutput.log`.
- [ ] Zero `[Error]` entries mentioning `npctalentsearch` or `NpcTalentSearch`.
- [ ] Pressing `F7` or clicking `尋才` opens the tab and displays filtered NPC cards.
- [ ] Clicking `詳情` opens the detail view with working circular `上一位` / `下一位` paging.

---

## Release

Requires SteamCMD; cover (`workshop\preview.jpg`) and description (`workshop\workshop_description.txt`) are picked up automatically:

```bat
REM Initial publish (writes git-ignored .env and workshop.vdf; default visibility 2 = Hidden)
mods\npc-talent-search\scripts\release.bat

REM Update existing Workshop item (reads .env, enforces existing publishedfileid)
mods\npc-talent-search\scripts\update.bat
```

- Switch visibility from `2` (Hidden) to `0` (Public) after verifying the Workshop install flow.
