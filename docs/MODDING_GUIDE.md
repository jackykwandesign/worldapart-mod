# 不問凡塵 (WorldApart) Modding Developer Guide

A self-contained technical reference for building, debugging, packaging, and publishing mods for **不問凡塵 (WorldApart)** (`Steam AppID: 4209920`).

---

## 1. Architecture Overview

- **Engine & Runtime:** Unity `2022.3.43f1` compiled with **IL2CPP** (`WorldApart.exe`, `GameAssembly.dll`, `WorldApart_Data\il2cpp_data\Metadata\global-metadata.dat`).
- **Data & Assets:**
  - Static game config tables are **Luban** JSON tables packed inside LZ4-compressed **YooAsset** bundles (`WorldApart_Data\StreamingAssets\yoo\DefaultPackage\*.bundle`) with a custom 16-byte `A1BNDLHP` header prefix.
  - Runtime tables are exposed through `Game.ConfigManager.T` (`LubanDatas.Tables`).
- **Modding Surfaces — When to Use Each:**
  - **Native `mod.json` (`schemaVersion: 5`):** Suitable for NPC avatars, portraits, videos, audio, and asset overrides (`spaces/`, `assets/`). Loaded from `%USERPROFILE%\AppData\LocalLow\Nuverse\WorldApart\Mods\` (local) or Steam Workshop.
  - **BepInEx 6 IL2CPP (`.NET 6` C# DLL):** **Required for gameplay, logic, UI, and numeric/table mods.** The game's built-in `table_patch` loader (`Game.Mod.ModConfigOverlay`) exists in the binary, but the in-game Mods UI (`UgcCinePanel.ToggleMod`) never writes `table_patch` entries into `MOD_ENABLED_ENTRIES_V2`, so native `table_patch` mods do not activate for Workshop subscribers in the current game build.

---

## 2. Development Environment & Monorepo Layout

### Key Game Paths
| Path | Purpose |
| :--- | :--- |
| `<GameDir>\WorldApart.exe` | Game executable (default Steam install folder name: `A1`) |
| `<GameDir>\GameAssembly.dll` | Compiled native IL2CPP game code |
| `<GameDir>\WorldApart_Data\il2cpp_data\Metadata\global-metadata.dat` | IL2CPP metadata & string literals |
| `<GameDir>\WorldApart_Data\StreamingAssets\yoo\DefaultPackage\*.bundle` | YooAsset asset & Luban table bundles |
| `<GameDir>\dotnet\` | Bundled `.NET 6.0.7` runtime DLLs (used by BepInEx 6) |
| `<GameDir>\BepInEx\core\` | `BepInEx.Core.dll`, `BepInEx.Unity.IL2CPP.dll`, `0Harmony.dll`, `Il2CppInterop.Runtime.dll`, `Mono.Cecil.dll` |
| `<GameDir>\BepInEx\interop\` | Generated managed proxy assemblies (`Game.dll`, `A1Framework.dll`, `Luban.Runtime.dll`, `Il2Cppmscorlib.dll`) + `MethodAddressToToken.db` |
| `<GameDir>\BepInEx\plugins\<ModName>\` | Plugin install location |
| `<GameDir>\BepInEx\config\<guid>.cfg` | Auto-generated plugin configuration files |
| `<GameDir>\BepInEx\LogOutput.log` | Primary BepInEx & HarmonyX runtime log |
| `%USERPROFILE%\AppData\LocalLow\Nuverse\WorldApart\Player.log` | Unity engine log |

### Prerequisites
- **BepInEx 6 IL2CPP** (`6.0.0-be.788` / Workshop prerequisite `3814675406`) installed and launched once so `BepInEx\interop\` is generated.
- **Compiler:** `.NET 6+ SDK` (`dotnet build`), **or** zero-SDK fallback using Windows' built-in `.NET 4.8` `csc.exe` (see Section 5).
- **SteamCMD:** Required for uploading/updating BepInEx mods on Steam Workshop.

### Monorepo Layout (Self-Standalone Per Mod)
Each mod lives under `mods/<mod-name>/` and is completely self-contained (`src/`, `workshop/`, `scripts/`, `README.md`, and local git-ignored `.env` + `workshop.vdf`):

```text
<repo-root>/
├── docs/
│   └── MODDING_GUIDE.md
├── mods/
│   └── <mod-name>/
│       ├── src/
│       │   ├── <ModName>.csproj          # .NET 6 BepInEx 6 IL2CPP project
│       │   └── Plugin.cs                 # BasePlugin entry point & HarmonyX patches
│       ├── workshop/                     # Exact folder uploaded to Steam Workshop
│       │   ├── <ModName>.dll             # Compiled plugin binary
│       │   ├── common.ps1                # Auto-locates WorldApart via appmanifest_4209920.acf
│       │   ├── install.ps1 / 安装.bat    # Copies DLL to <GameDir>\BepInEx\plugins\<ModName>\
│       │   ├── uninstall.ps1 / 卸载.bat  # Removes DLL & config
│       │   ├── preview.jpg               # Workshop cover image (< 1 MB)
│       │   ├── workshop_description.txt  # Multi-line Workshop description (synced into workshop.vdf)
│       │   └── 使用说明.txt              # Offline subscriber instructions
│       ├── scripts/
│       │   ├── build.ps1                 # Compiles src/ into workshop/<ModName>.dll
│       │   ├── release.ps1 / release.bat # Initial Workshop publish (writes local .env & workshop.vdf)
│       │   └── update.ps1 / update.bat   # Safe update-only script (reads .env, enforces existing ID)
│       └── README.md
├── .gitignore                            # Ignores **/.env, **/workshop.vdf, **/bin/, **/obj/
└── README.md
```

---

## 3. Discovering Game APIs & Data

You can inspect everything in the game with PowerShell + `BepInEx\core\Mono.Cecil.dll` (no external decompiler required):

1. **Inspect managed proxy types (`BepInEx\interop\Game.dll`):**
   - Load `Mono.Cecil.dll` and read `Game.dll` to list namespaces, classes, properties, backing fields (`_<name>_k__BackingField`), and exact method parameter signatures.
   - Check whether ID wrapper types (e.g. `LubanDatas.TbItemId`) are value types (`IsValueType == true`, access `.Value`) and note that collections are `Il2CppSystem.Collections.Generic.List<T>` / `Dictionary<K,V>`.
2. **Trace native call graphs (`MethodAddressToToken.db` + `GameAssembly.dll`):**
   - `BepInEx\interop\MethodAddressToToken.db` (`UMTM` v1) maps `Game.dll` metadata tokens (`asmIdx == 0`) to native RVAs in `GameAssembly.dll`.
   - Convert RVAs to PE file offsets via section headers, then scan `0xE8`/`0xE9` (`CALL`/`JMP`) instructions to verify what a game method actually calls at runtime (and whether it calls property getters or reads backing fields inline).
3. **Inspect string literals (`global-metadata.dat`):**
   - Header offsets `8..20` (`stringLiteralOffset`, `stringLiteralSize`, `stringLiteralDataOffset`, `stringLiteralDataSize`) let you search exact log prefixes, PlayerPrefs keys, and internal names.
4. **Extract base Luban JSON tables (`DefaultPackage\*.bundle`):**
   - Search `.bundle` files for the table name (e.g., `tbnpcbagrule`).
   - If the file starts with `A1BNDLHP`, read the 32-bit LE header length at offset `12` (`baseOff = 16`), skip to `UnityFS`, LZ4-decompress the blocks info and data blocks, and extract the UTF-8 JSON array.

---

## 4. Writing a BepInEx 6 IL2CPP Plugin

### Entry Point & Config
- Subclass `BepInEx.Unity.IL2CPP.BasePlugin` and decorate with `[BepInPlugin(Guid, Name, Version)]`.
- Expose tunable values with `Config.Bind("General", "Key", defaultValue, "Description")`, which creates `<GameDir>\BepInEx\config\<Guid>.cfg` on first launch.

### HarmonyX Patching Rules for IL2CPP
1. **One `[HarmonyPatch]` class per target method:**
   ```csharp
   [HarmonyPatch(typeof(Game.ConfigManager), "PublishTables")]
   internal static class PublishTablesPatch
   {
       [HarmonyPostfix]
       private static void Postfix(LubanDatas.Tables tables) { /* ... */ }
   }
   ```
   Register all patches in `Load()` via:
   ```csharp
   var harmony = new Harmony(Guid);
   harmony.PatchAll(typeof(Plugin).Assembly);
   ```
2. **Prefer data-lifecycle hooks + backing-field writes:**
   - Native IL2CPP code frequently inlines property getters and reads C++ fields directly.
   - Mutate `item._<prop>_k__BackingField` directly when tables are loaded/published (`ConfigManager.PublishTables`, `ConfigManager.LoadTables`) and/or right before cached structures are built (e.g., `NpcBagRule.GetPreparedSupply` prefix).
   - If you also postfix a getter (`get_<prop>`), read `_<prop>_k__BackingField` (not the property getter) inside your mutation helper so you don't read back your own postfixed return value and skip the write.
3. **Always log attached hooks on startup:**
   ```csharp
   foreach (var m in harmony.GetPatchedMethods())
       Log.LogInfo(string.Format("Hooked: {0}.{1}", m.DeclaringType != null ? m.DeclaringType.FullName : "?", m.Name));
   ```

---

## 5. Building & Local Verification

### Option A — Standard `.NET 6+ SDK`
```powershell
dotnet build src\<ModName>.csproj -c Release -p:GameDir="D:\SteamLibrary\steamapps\common\A1"
```
Reference `BepInEx.Core`, `BepInEx.Unity.IL2CPP`, `0Harmony`, `Il2CppInterop.Runtime`, `Il2Cppmscorlib`, `A1Framework`, `Game`, and `Luban.Runtime` with `<Private>false</Private>`.

### Option B — Zero-SDK Windows Fallback (`csc.exe`)
If `dotnet` SDK is not installed, keep `Plugin.cs` C# 5 compatible (e.g., `string.Format` instead of `$"..."`) and compile using `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` with `/nostdlib /noconfig /target:library`, referencing:
- `<GameDir>\dotnet\System.Private.CoreLib.dll`, `System.Runtime.dll`, `netstandard.dll`, `mscorlib.dll`, `System.Collections.dll`, `System.Linq.dll`
- `<GameDir>\BepInEx\core\BepInEx.Core.dll`, `BepInEx.Unity.IL2CPP.dll`, `0Harmony.dll`, `Il2CppInterop.Runtime.dll`
- `<GameDir>\BepInEx\interop\Il2Cppmscorlib.dll`, `A1Framework.dll`, `Game.dll`, `Luban.Runtime.dll`

Verify the output DLL's references with `Mono.Cecil` to confirm it references `System.Private.CoreLib 6.0.0.0` (pure `.NET 6`, no `.NET Framework 4.0` references).

### Local Install & Test
1. Close `WorldApart.exe` completely (never overwrite DLLs while running).
2. Run `mods\<mod-name>\workshop\安装.bat` (or copy `<ModName>.dll` into `<GameDir>\BepInEx\plugins\<ModName>\`).
3. Launch the game via Steam and verify both in-game behavior and logs (Section 6).

---

## 6. Log Inspection & Diagnostics Guideline

When testing a new mod or investigating why a mod did not take effect, inspect logs in this exact order:

### 1. `<GameDir>\BepInEx\LogOutput.log` (Primary Plugin Log)
Check top-to-bottom for these four checkpoints:
1. **Plugin Discovery & Load:**
   - Look for `[Info : BepInEx] X plugins to load` and `[Info : BepInEx] Loading [<PluginName> <Version>]`.
   - If missing: verify the `.dll` is under `BepInEx\plugins\`, targets `.NET 6`, and has `[BepInPlugin(...)]`.
2. **Hook Attachment:**
   - Look for your startup `Hooked: <Namespace.Type>.<Method>` lines (and verify count > 0).
   - If `0` hooks attached: check `[HarmonyPatch]` class attributes or verify the target method name/signature still exists in `BepInEx\interop\Game.dll` after a game patch.
3. **Runtime Execution:**
   - Look for your hook trigger logs (e.g., `PublishTables: updated ...`, `CheckAndSupplyAll(...) triggered`).
   - If hooks attached but never fired: the game took a different code path — trace callers in `GameAssembly.dll` (Section 3).
4. **Errors vs. Known Harmless Warnings:**
   - Look for `[Error : ...]` or exceptions mentioning your plugin namespace/GUID.
   - *Ignore known harmless noise:* `HarmonyX` `ReflectionTypeLoadException` warnings for `UnityEngine.CoreModule` (`LightProbesQueryDisposeJob` / `<>c`) are triggered by other plugins scanning all assemblies and do not affect targeted `[HarmonyPatch(typeof(...))]` hooks.

### 2. `%USERPROFILE%\AppData\LocalLow\Nuverse\WorldApart\Player.log` (Unity Engine Log)
- Useful for finding runtime entity IDs during live testing (e.g., `spaces/12072/npc_120702/b1.mp4` identifies the exact `npcId = 120702` you are talking to).
- Check for `[Mod]` log lines if testing native `mod.json` / `ModConfigOverlay` behavior, or uncaught Unity/IL2CPP exceptions.

### 3. `<GameDir>\BepInEx\config\<Guid>.cfg`
- Confirm the `.cfg` file was generated after first launch and reflects your expected runtime settings.

---

## 7. Packaging for End Users

Because Steam Workshop downloads BepInEx mods to `steamapps\workshop\content\4209920\<WorkshopID>\` rather than `BepInEx\plugins\`, package `workshop/` so subscribers have both one-click and manual install paths:
- **`common.ps1`:** Reads `HKCU:\Software\Valve\Steam` → `steamapps\libraryfolders.vdf` → `appmanifest_4209920.acf` to auto-locate `WorldApart.exe`, verifies `WorldApart` is not running, and checks for `BepInEx\core\BepInEx.Unity.IL2CPP.dll`.
- **`install.ps1` / `安装.bat` & `uninstall.ps1` / `卸载.bat`:** UTF-8 (`chcp 65001`) wrappers copying/removing `<ModName>.dll` in `<GameDir>\BepInEx\plugins\<ModName>\`.
- **`workshop\使用说明.txt` & `workshop\workshop_description.txt`:** Document features, the BepInEx 6 IL2CPP prerequisite (`3814675406`), auto install (`安装.bat`), manual install path, config keys, uninstall steps, and source repo URL.
- **`workshop\preview.jpg`:** Cover image strictly **under 1 MB** (1:1 square crops cleanly across Steam thumbnails).

---

## 8. Publishing & Updating (GitHub + Steam Workshop)

### GitHub Hygiene
- Never commit game interop DLLs (`Game.dll`, etc.), Steam credentials, local `workshop.vdf`, or `.env`.
- Keep `**/.env`, `**/workshop.vdf`, `**/bin/`, and `**/obj/` in the root `.gitignore`.

### Steam Workshop via SteamCMD
The in-game Workshop uploader only accepts native `mod.json` packs; upload `workshop/` with **SteamCMD**:
1. **Initial Publish (`mods\<mod-name>\scripts\release.bat` / `release.ps1`):**
   - Builds the DLL, validates `workshop/` + `workshop\preview.jpg` (< 1 MB), generates `workshop.vdf` with `appid "4209920"`, `publishedfileid "0"`, and `visibility "2"` (Hidden for safe end-to-end testing).
   - Runs `steamcmd +login <SteamUser> +workshop_build_item workshop.vdf +quit`.
   - On success, saves non-sensitive defaults (`APP_ID`, `PUBLISHED_FILE_ID`, `STEAMCMD_PATH`, `GAME_DIR`, `VISIBILITY`, `PREVIEW_FILE`) to `mods\<mod-name>\.env`.
2. **Workshop Page Setup:**
   - Open `https://steamcommunity.com/sharedfiles/filedetails/?id=<PUBLISHED_FILE_ID>`, link **Required Items** → `3814675406` (BepInEx 6 IL2CPP), test subscribing + running `安装.bat` from the Workshop download folder, then switch visibility to **Public (`0`)**.
3. **Subsequent Updates (`mods\<mod-name>\scripts\update.bat` / `update.ps1`):**
   - Prefills defaults from `mods\<mod-name>\.env`, enforces a non-zero `publishedfileid` (never creates a duplicate Workshop item), rebuilds, syncs `workshop_description.txt` & `preview.jpg`, updates Steam Workshop, and writes any changed defaults back to `.env`.

---

## 9. Troubleshooting & Known Platform Limitations

| Symptom | Root Cause | Fix |
| :--- | :--- | :--- |
| Native `table_patch` mod shows checked in `模组` UI but has no effect | `UgcCinePanel.ToggleMod` only updates `MOD_DISABLED_PACKAGES_V1`; `ModRegistry.ActiveUnits(TablePatch)` requires `MOD_ENABLED_ENTRIES_V2` | Use a BepInEx 6 IL2CPP plugin instead |
| Plugin loads in `LogOutput.log`, but patch never runs | `[HarmonyPatch]` placed only on methods inside a class without `[HarmonyPatch]` on the class | Put `[HarmonyPatch(typeof(...), "...")]` on each patch class and use `harmony.PatchAll(typeof(Plugin).Assembly)` |
| Getter postfix runs, but game logic still uses vanilla value | Native IL2CPP method reads `_<prop>_k__BackingField` inline instead of calling `get_<prop>()` | Mutate `_<prop>_k__BackingField` directly in `PublishTables` / `LoadTables` / prepare hooks |
| Steam Workshop description shows literal `\n` and `\\` | SteamCMD VDF parser does not unescape `\n` or `\\` in `"description"` | Write real multi-line text and single `\` in `"description"` (only sanitize raw `"` quotes) |
| `steamcmd.exe` not auto-detected | Valve's `steamcmd.zip` does not add itself to `PATH` or Registry | Pass `-SteamCmdPath` once (saved to `.env` for future updates) or add its folder to `PATH` |
| `csc.exe` fallback fails with `CS0008` on `UnityEngine.CoreModule.dll` | `Il2CppInterop` emits a self-referencing `AssemblyRef` in `UnityEngine.CoreModule.dll` that `.NET 4.8 csc.exe` cannot resolve | Use `Mono.Cecil` in `build.ps1` to rewrite self-referencing `BaseType`s to local `TypeDef`s and remove the self `AssemblyRef` into a temporary copy under `src\obj\csc-refs\` (see `mods/batch-trade/scripts/build.ps1`) |
