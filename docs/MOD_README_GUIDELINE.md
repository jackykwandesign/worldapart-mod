# Mod README Guideline (`mods/<mod-name>/README.md`)

A standard for writing developer-facing `README.md` files across all mods in this monorepo.

---

## 1. Core Principles

- **Intro-level developer doc:** Explain *what* features the mod provides, *what* files it contains, and *how* to configure, build, install, debug, and release it — not *how* internal mechanics work.
- **Short bullets & tables:** Use concise 1-line bullets and compact tables; avoid paragraph-length bullets.
- **No low-level deep dives:** Exclude implementation internals, hook tables, API symbol dumps, and compiler/runtime constraints.
- **Zero duplication:** State each fact once. Use a tree diagram only for file structure.
- **Match disk truth:** Every file path, `.cfg` key, and script command must match the actual repository.

---

## 2. Sections Definition

Follow this exact top-to-bottom order. All sections are required unless marked **(optional)**.

### 1. Title & Summary
- Heading: `# <中文名稱> (<English Name>)`.
- Follow with a 1-line feature summary stating what the mod does for the user — no implementation, UI widget, or config details.

### 2. Quick Nav (optional)
- Single line of inline anchor links to major sections (`[Screenshots](#in-game-screenshots) · [Features](#features) · ...`), placed above the preview image for fast jumping.

### 3. Preview Picture
- Embed `![<Mod Name>](workshop/preview.jpg)`.

### 4. Game & Mod Info
- Compact 2-column table: `Game`, `Steam AppID`, `Plugin GUID`, `Version`, `Runtime`, `Prerequisites`, and `Steam Workshop`.

### 5. In-Game Screenshots
- 2–3 screenshots stored under `screenshots/` (or a commented placeholder block until captured).

### 6. Features
- Group into 2–4 short sub-groups (e.g. Entry Points, Core Features, Actions) with 1-line capability-first bullets (e.g. "Filter NPCs by…", "Sort results by…").
- Use compact tables for multi-option lists (sort modes, hotkeys, presets).
- Focus on what features the mod provides — avoid listing limitations, edge-case exclusions, or UI/technical layout details.

### 7. Architecture & Layout
- **Component Overview:** One high-level `mermaid` `flowchart` (5–8 nodes) showing user entry, mod modules, and game touchpoints.
- **UI Layout Wireframe (optional, UI mods only):** Clean ASCII `text` wireframe of added or modified UI.

### 8. File Structure & Purpose
- **Tree diagram only:** One annotated ASCII `text` block listing tracked files under `mods/<mod-name>/` with a short `#` comment per file. Do not add a companion table.

### 9. Configuration
- State the exact `.cfg` file path followed by a table (`Section`, `Key`, `Type`, `Default`, `Description / Range`).

### 10. Build
- Copy-pasteable `scripts\build.bat` / `scripts\build.ps1` commands and output DLL path.

### 11. Install
- Copy-pasteable `workshop\安裝.bat` / `workshop\卸載.bat` commands plus the manual install path.

### 12. Debug
- How to enable debug logging (if applicable), log file paths (`BepInEx\LogOutput.log`, `Player.log`), and a short 3–4 item verification checklist.

### 13. Release
- Copy-pasteable `scripts\release.bat` (initial publish) and `scripts\update.bat` (existing item update) commands, plus a 1-line visibility reminder (`2` Hidden → `0` Public).

---

## 3. Copy-Paste Starter Template

````markdown
# <中文名稱> (<English Name>)

One-line feature summary of what this mod does for the user (no implementation, UI, or config details).

[Screenshots](#in-game-screenshots) · [Features](#features) · [Architecture](#architecture--layout) · [Files](#file-structure--purpose) · [Configuration](#configuration) · [Build](#build) · [Install](#install) · [Debug](#debug) · [Release](#release)

![<中文名稱> (<English Name>)](workshop/preview.jpg)

| Field | Value |
| :--- | :--- |
| **Game** | 不問凡塵 (WorldApart) (`WorldApart.exe`) |
| **Steam AppID** | `4209920` |
| **Plugin GUID** | `com.local.buwenfanchen.<modid>` |
| **Version** | `1.0.0` |
| **Runtime** | BepInEx 6 (IL2CPP) / `.NET 6.0` |
| **Prerequisites** | BepInEx 6 IL2CPP ([Workshop #3814675406](https://steamcommunity.com/sharedfiles/filedetails/?id=3814675406)) |
| **Steam Workshop** | Unpublished *(or `[Workshop #<ID>](https://steamcommunity.com/sharedfiles/filedetails/?id=<ID>)`)* |

---

## In-Game Screenshots

Place captured PNGs under `mods/<mod-name>/screenshots/` and uncomment below:

<!--
![Main View](screenshots/main.png)
![Feature Detail](screenshots/detail.png)
-->

---

## Features

- **Entry Points:**
  - Short 1-line description of how the player opens or triggers the mod.
- **Core Capabilities:**
  - Short 1-line bullet per capability.
  - Short 1-line bullet per capability.

| Control / Option | Behavior |
| :--- | :--- |
| `<Label>` | Concise 1-line description. |

---

## Architecture & Layout

### Component Overview

```mermaid
flowchart LR
    Entry["User Entry / Hotkey"] --> Mod["Mod Controller / UI"]
    Mod --> Data["Game Tables & Runtime State"]
    Mod --> Actions["In-Game Panels & Navigation"]
```

### UI Layout Wireframe

```text
+-------------------------------------------------------+
| Wireframe of added / modified UI (omit if headless)   |
+-------------------------------------------------------+
```

---

## File Structure & Purpose

```text
mods/<mod-name>/
├── README.md                              # Developer introduction & workflow reference
├── scripts/
│   ├── build.bat                          # Interactive wrapper for build.ps1
│   ├── build.ps1                          # Compiles src/ into workshop/<ModName>.dll
│   ├── release.bat                        # Interactive initial Steam Workshop publish wrapper
│   ├── release.ps1                        # Builds, validates workshop/, and publishes via SteamCMD
│   ├── update.bat                         # Interactive Steam Workshop update wrapper (reads .env)
│   └── update.ps1                         # Updates existing Workshop item (-RequireExistingId)
├── src/
│   ├── <ModName>.csproj                   # .NET 6.0 BepInEx 6 IL2CPP project file
│   ├── Plugin.cs                          # Plugin entry point, config bindings, and lifecycle
│   └── Patches.cs                         # Game integration patches
└── workshop/
    ├── <ModName>.dll                      # Compiled plugin binary distributed via Workshop
    ├── common.ps1                         # Locates WorldApart.exe via Steam appmanifest_4209920.acf
    ├── install.ps1 / 安裝.bat             # Installs DLL into <GameDir>\BepInEx\plugins\<ModName>\
    ├── uninstall.ps1 / 卸載.bat           # Removes installed DLL and .cfg file
    ├── preview.jpg                        # 16:9 Traditional Chinese Workshop cover (< 1 MB)
    ├── workshop_description.txt           # Traditional Chinese Steam Workshop description
    └── 使用說明.txt                       # Traditional Chinese offline subscriber guide
```

---

## Configuration

Auto-generated on first launch at `<GameDir>\BepInEx\config\com.local.buwenfanchen.<modid>.cfg`:

| Section | Key | Type | Default | Description / Range |
| :--- | :--- | :--- | :--- | :--- |
| `General` | `ExampleKey` | `bool` | `true` | Short 1-line description. |

---

## Build

Compiles `src/` into `workshop/<ModName>.dll` (auto-uses `.NET 6+ SDK` or Windows `csc.exe` fallback):

```powershell
# Default build (auto-detects Steam game folder)
mods\<mod-name>\scripts\build.bat

# Explicit game directory or forced csc.exe fallback
powershell -NoProfile -ExecutionPolicy Bypass -File mods\<mod-name>\scripts\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\A1" -ForceCsc
```

---

## Install

Close `WorldApart.exe` before installing or uninstalling:

```bat
REM Install to <GameDir>\BepInEx\plugins\<ModName>\
mods\<mod-name>\workshop\安裝.bat

REM Uninstall plugin DLL and .cfg
mods\<mod-name>\workshop\卸載.bat
```

- **Manual install:** Copy `workshop\<ModName>.dll` to `<GameDir>\BepInEx\plugins\<ModName>\`.

---

## Debug

- **Debug flag (optional):** Set `<DebugKey> = true` in `<GameDir>\BepInEx\config\com.local.buwenfanchen.<modid>.cfg`.
- **Logs:** `<GameDir>\BepInEx\LogOutput.log` (plugin) and `%USERPROFILE%\AppData\LocalLow\Nuverse\WorldApart\Player.log` (Unity).

**Verification Checklist:**
- [ ] `Loading [<PluginName> <Version>]` appears in `LogOutput.log`.
- [ ] Zero `[Error]` entries mentioning the plugin GUID or namespace.
- [ ] Primary in-game trigger and UI behave as expected.

---

## Release

Requires SteamCMD; cover (`workshop\preview.jpg`) and description (`workshop\workshop_description.txt`) are picked up automatically:

```bat
REM First publish (writes git-ignored .env and workshop.vdf; default visibility 2 = Hidden)
mods\<mod-name>\scripts\release.bat

REM Update existing Workshop item (reads .env, enforces existing publishedfileid)
mods\<mod-name>\scripts\update.bat
```

- Switch visibility from `2` (Hidden) to `0` (Public) after verifying the Workshop install flow.
````
