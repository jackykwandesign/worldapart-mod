# 不問凡塵 (WorldApart) Mods Monorepo

A collection of standalone **BepInEx 6 (IL2CPP)** mods and developer documentation for **不問凡塵 (WorldApart)** (`Steam AppID: 4209920`).

## Mods

| Mod | Description | Steam Workshop |
| :--- | :--- | :--- |
| [`mods/monthly-restock-9999`](mods/monthly-restock-9999/README.md) | Raises monthly (`EVERY_MONTH`) NPC shop restock quantities to `9999` (configurable; skips Spirit Stones by default). | [Workshop #3855656764](https://steamcommunity.com/sharedfiles/filedetails/?id=3855656764) |
| [`mods/batch-trade`](mods/batch-trade/README.md) | Adds `-10`/`-5`/`+5`/`+10` native-style buttons and `Shift`/`Ctrl` modifiers to the quantity popup, plus `Shift`/`Ctrl + Click` direct-to-cart quick trading. | [Workshop #3855900957](https://steamcommunity.com/sharedfiles/filedetails/?id=3855900957) |

## Repository Structure

Each mod under `mods/<mod-name>/` is self-contained — see each mod's own `README.md` for its internal file layout:

```text
.
├── docs/
│   └── MODDING_GUIDE.md          # End-to-end WorldApart modding & log inspection developer guide
├── mods/
│   ├── batch-trade/              # See mods/batch-trade/README.md
│   └── monthly-restock-9999/     # See mods/monthly-restock-9999/README.md
├── .gitignore
├── LICENSE
└── README.md
```

## Developer Documentation

See [docs/MODDING_GUIDE.md](docs/MODDING_GUIDE.md) for the complete guide to reverse-engineering `Game.dll` / `GameAssembly.dll`, writing IL2CPP HarmonyX hooks, inspecting `BepInEx\LogOutput.log` and `Player.log`, building without `.NET SDK`, and publishing/updating mods via SteamCMD.

## Adding a New Mod

1. Create `mods/<new-mod-name>/` with `src/`, `workshop/`, `scripts/`, and `README.md` (you can copy `mods/monthly-restock-9999/scripts/` and `workshop/common.ps1` as a template).
2. Local `mods/<new-mod-name>/.env` and `mods/<new-mod-name>/workshop.vdf` are automatically ignored by the root `.gitignore`.
3. Add the new mod to the **Mods** table above.
