# 全境尋才・天賦檢索 (NPC Talent Search)

![全境尋才・天賦檢索 (NPC Talent Search)](workshop/preview.jpg)

| Field | Value |
| :--- | :--- |
| **Game** | 不問凡塵 (WorldApart) (`WorldApart.exe`) |
| **Steam AppID** | `4209920` |
| **Plugin GUID** | `com.local.buwenfanchen.npctalentsearch` |
| **Version** | `1.0.0` |
| **Runtime** | BepInEx 6 (IL2CPP) / `.NET 6.0` |
| **Steam Workshop** | Unpublished (`publishedfileid = 0` until first `scripts\release.bat` run) |

---

## In-Game Screenshots

Place captured PNGs under `mods/npc-talent-search/screenshots/` and uncomment the stubs below:

<!--
![Dashboard Main](screenshots/dashboard-main.png)
![Talent Picker Popup](screenshots/talent-picker.png)
![NPC Detail and Visit Navigation](screenshots/detail-and-visit.png)
-->

---

## Features

- **Entry points:**
  - **`尋才` navbar tab:** `PausePanelRefreshVisibleTabsPatch` appends a `CommonTabCellData` tab (`Desc = "尋才"`, synthetic ID `(PanelId)901529`) immediately after `同道` (`PanelId.NpcDaoAllyPanel`) when present, or at the end of `PausePanel._visibleTabPanelIds` before `同道` unlocks. Single-tab modal openings (`Il2CppSafe.HasSingleTabPanel`) are skipped.
  - **Global hotkey (`F7`):** `Plugin.HotkeyRunner.Update()` calls `Plugin.PollGlobalHotkey()` using `[General] ToggleHotkey` (default `F7`, `None` disables). When a world is loaded, no `TMP_InputField`/`InputField` is focused globally, and `PanelId.BattleHudPanel` is inactive: opens `PausePanel` directly onto `尋才` if closed, switches to `尋才` if another tab is open, or closes `PausePanel` if `尋才` is already visible.
- **Filters & sorting:**
  - **Empty/initial gate:** `SearchQuery.HasActiveFilter()` requires a selected town, `>= 1` selected talent, or non-whitespace name query; otherwise the grid stays empty with `"請選擇城鎮、天賦或輸入修士名稱以開始搜尋"`.
  - **`<城鎮篩選>` (`城鎮：全部 ▼`):** Single-select dropdown populated from `TbTown` (`townName`, `displayOrder`, `sceneIdGroup`) and `Space.fatherSpace_Ref` parent traversal (up to 12 hops, falling back to `SpaceType.MAIN` / root `Space.spaceName` or `NpcDaoAllyPresentation.ResolveVisitLocation`), displaying live NPC counts per location (`DisplayName (NpcCount)`).
  - **`<天賦篩選>` (`天賦篩選 ▼`):** Multi-select popup (`590x510`, with visible vertical scrollbar) listing `TbNpcTalent` entries sorted by `Quality` descending (`5` Red `#E3534D` -> `4` Gold `#E6B44C` -> `3` Purple `#B673E8` -> `2` Blue `#5AA9E6` -> `1` Green `#6AC47E`), then `Category` ascending, then `Id` ascending, with `[分類]` tag and live `HolderCount` (`(N人)`). Includes keyword search (`搜尋天賦名稱或效果關鍵字…`, matching `name` and `effect_desc`), `☑ 隱藏無修士天賦` checkbox (default `true`; keeps already-selected IDs visible), quality tabs (`全部品質`, `紅`, `金`, `紫`, `藍`, `綠`), usage category tabs (`全部分類`, `戰鬥`, `技藝`, `探索`, `商貿`, `社交`, `性格`), and `清空已選` button.
  - **`<☑ 含未激活修士>`:** Checkbox initialized from `[General] DefaultIncludeUnactivated` (`true`). Controls `world.IterNpcModels(includeUnactivated)` and `!npc.IsWorldActive` filtering. Retired NPCs (`WorldEntityStatus.Retired`), pets (`cfg.isPet`), non-inspectable NPCs (`!cfg.can_open_detail_panel`), and killed static NPCs (`world.IsStaticNpcKilled`) are always excluded.
  - **`<修士名稱搜尋>` (`搜尋修士名稱…`):** Single-line `TMP_InputField` (`characterLimit = 40`) with `0.16s` (`160 ms`) unscaled-time debounce (`NameSearchDebounceSec = 0.16f`) matching lowercase cross-script strings combining current locale, `zh-Hant`, `zh-Hans`, and `en-US` (`Il2CppSafe.BuildSearchBlob`).
  - **Selected talent chips & `<☐ 同時符合>` (`Row2_TalentChips`):** Visible when `>= 1` talent is selected; displays quality-colored removable chips (`Name ×`, sorted by quality descending). When `>= 2` talents are selected, `<☐ 同時符合>` (`SearchQuery.MatchAllTalents`) toggles between OR (`false`, default) and AND (`true`).
  - **`<排序>` (`排序：修為境界 ▼`):** 3 sort modes in `NpcTalentIndex.Query`:
    - `修為境界（高→低）` (`NpcSortMode.RealmDesc`, default): `RealmId` desc -> `LayerId` desc -> `MaxTalentQuality` desc -> `HighTierTalentCount` (`Quality >= 4`) desc -> `Intimacy` desc -> `NpcIdValue` asc.
    - `天賦品質（高→低）` (`NpcSortMode.TalentQualityDesc`): `MaxTalentQuality` desc -> `HighTierTalentCount` desc -> `RealmId`/`LayerId` desc -> `Intimacy` desc -> `NpcIdValue` asc.
    - `好感度（高→低）` (`NpcSortMode.IntimacyDesc`): `Intimacy` desc -> `RealmId`/`LayerId` desc -> `MaxTalentQuality` desc -> `NpcIdValue` asc.
  - **`重置` (`BtnReset`):** Clears selected town, selected talents, name search input, and talent popup search input; resets `MatchAllTalents = false`, `SortMode = RealmDesc`, `PageIndex = 0`, and `IncludeUnactivated` to `DefaultIncludeUnactivated`.
  - **Pagination (`PaginationBar`):** Slices `_lastResults` by `Plugin.GetPageSize()` (default `25`, clamped `5`–`120`); automatically hidden when total pages `<= 1` or when `NpcDetailPanel` covers the view.
- **Card interactions:**
  - **Reused native `AllyCard` (`allyRow_Template1`):** Loads `Assets/Res/GUI/Prefabs/UPF/NpcDaoAlly/NpcDaoAllyPanel.prefab` read-only, extracts the parchment background `Sprite` (`background.png`) and the single card template `allyRow_Template1` (from `ItemsPresenter._templateEntries` / `UPFViewBase.Def.templatePresenters`), and pools card clones inside our own 5-column `GridLayoutGroup` (`CardScrollView`). Each card binds `new DaoAllyItem(npc)` via `UPFViewBase.SetRuntimeContext(item, _cardCommandCallerView, item)` (retaining native portraits, realm, elements, talent badges, and `NpcTalentTooltip` hover popovers), and hides its `remove` button (`slot.RemoveBtn.SetActive(isAlly)`) unless `NpcRelationManager.Instance.IsDaoAlly(item.Id)` is `true`.
  - **`詳情` (`OnCardDetailRequested`):** Sets `Plugin.ActiveDetailSessionIds` to `_lastResultIds` (all filtered results across all pages; cleared on `NpcDetailPanel.OnHide`) and opens `PanelId.NpcDetailPanel` via `detailPanel.SetDaoAllyData(npcId)`. `SetDaoAllyData` + `GameWorldModel.GetNpc` patches keep unactivated results in the pager, and `NpcDaoAllyDetailViewModel` `Previous`/`Next` patches loop circularly across all matches. `SyncDetailOverlayCoverage` toggles `_mainColumnGo.SetActive(!covered)`, leaving only the native parchment `Background` behind `NpcDetailPanel`.
  - **`拜訪` (`OnCardVisitRequested`):** When `npc.IsWorldActive && npc.CurrentSpace != null && npc.CurrentSpace.IsWorldActive`, resolves location via `NpcDaoAllyPresentation.ResolveVisitLocation(npc.CurrentSpace)` and calls `TrackingTargetNavigator.Navigate(new QuestTrackingTarget(TrackingTargetType.Npc, npcId.Value), locationName)`. Otherwise (or on `TrackingTargetNavigationResult.Failed`), displays `TbStrConfig.NPC_DAO_ALLY_TRACE_UNAVAILABLE` via `MessageTipManager.Instance.ShowTipRaw`.
  - **`解除` (`OnCardRemoveRequested`):** Visible only on actual Dao Allies; opens `CommonConfirm.Show(NpcDaoAllyPresentation.CreateRemoveConfirmation(sel.Name))`; confirming calls `relMgr.TryRemoveDaoAlly(npcId, out failure)` and refreshes results (or calls `NpcDaoAllyPresentation.ShowFailure(failure)`).

---

## Architecture & Layout

### Runtime Component Diagram

```mermaid
flowchart LR
    Hotkey["Plugin.HotkeyRunner (F7)"] -->|"ShowPanelById / ChangeToTabIndex"| Pause["PausePanel + HarmonyX Hooks (Patches.cs)"]
    Pause -->|"OnTabChange / Update / OnHide"| View["TalentSearchTabView (MainColumn VerticalLayoutGroup)"]
    View -->|"Query & EnsureBuilt"| Index["NpcTalentIndex + SearchQuery"]
    Index -->|"Reads tables"| Tables["ConfigManager.T (TbNpcTalent, TbTown, TbSpace, TbStrConfig)"]
    Index -->|"IterNpcModels"| World["GameStoreManager.CurrentGameWorld"]
    View -->|"LoadResAsync (read-only extract)"| Asset["NpcDaoAllyPanel.prefab -> allyRow_Template1 + background.png"]
    Asset -->|"Pooled 5-col GridLayoutGroup"| Cards["Native AllyCard (DaoAllyItem + NpcTalentTooltip)"]
    Cards -->|"OnCardDetailRequested + ActiveDetailSessionIds"| Detail["NpcDetailPanel (Circular 上一位 / 下一位)"]
    Cards -->|"OnCardVisitRequested"| Nav["TrackingTargetNavigator.Navigate"]
    Cards -->|"OnCardRemoveRequested (allies only)"| Confirm["CommonConfirm"]
```

### UI Layout Wireframe

```text
+---------------------------------------------------------------------------------------------------+
| PausePanel Top Navbar (CommonTabBar):  ...  |  同道  | [尋才] |  ...                              |
+---------------------------------------------------------------------------------------------------+
| NpcTalentSearch_TabRoot (Full Stretch)                                                            |
|  Background: native parchment sprite (remains visible behind NpcDetailPanel)                      |
|  MainColumn (VerticalLayoutGroup, HorizontalMargin = 80px; SetActive(!coveredByDetail)):          |
|   1. TopNavbarSpacer (~92px measured from PausePanel.TabBar; prevents navbar overlap)             |
|   2. FilterBar (auto-height):                                                                     |
|       Row 1 (38px): [城鎮：全部 ▼] [天賦篩選 ▼] [☑ 含未激活修士] [搜尋修士名稱…] [排序 ▼] [重置]  0 位 |
|       Row 2 (32px, visible when >= 1 talent selected):                                            |
|                     [☐ 同時符合 (when >= 2)] [紅天賦 ×] [金天賦 ×] ...                            |
|   3. CardArea (flexibleHeight = 1):                                                               |
|       - CardScrollView (ScrollRect + vertical gold Scrollbar + 5-col GridLayoutGroup)             |
|         -> Pooled native AllyCard instances (allyRow_Template1); remove btn shown only for allies |
|       - OR EmptyPrompt when no active filter or 0 matches                                         |
|   4. PaginationBar (42px; hidden when totalPages <= 1):                                           |
|                               [◀ 上一頁]   第 X / Y 頁（共 N 位）   [下一頁 ▶]                     |
|  PopupLayer (over PopupBackdrop click-to-dismiss layer when opened):                              |
|   - TownPopup (260x380 + Scrollbar): "全部城鎮 (N)" + TownOption rows "(NpcCount)"                |
|   - TalentPopup (590x510 + Scrollbar): [關鍵字輸入] [☑ 隱藏無修士天賦] [清空已選]                   |
|       | [全部品質][紅][金][紫][藍][綠] | [全部分類][戰鬥][技藝][探索][商貿][社交][性格] | Rows     |
|   - SortPopup (184x126): [修為境界（高→低）] [天賦品質（高→低）] [好感度（高→低）]                  |
+---------------------------------------------------------------------------------------------------+
```

### Live Game APIs & Tables Used

| Assembly | Class / Type | Members Used at Runtime |
| :--- | :--- | :--- |
| `Game.dll` | `Game.ConfigManager` | `T` (`LubanDatas.Tables`) |
| `Game.dll` | `LubanDatas.TbNpcTalent` / `NpcTalent` | `DataList`, `id.Value`, `quality`, `name`, `effect_desc`, `category`, native `NativeFieldInfoPtr__preview_only_k__BackingField` |
| `Game.dll` | `LubanDatas.TbTown` / `Town` | `DataList`, `id.Value`, `townName`, `displayOrder`, `sceneIdGroup` (`List<TbSpaceId>`) |
| `Game.dll` | `LubanDatas.TbSpace` / `Space` | `GetOrDefault(TbSpaceId)`, `id.Value`, `spaceType` (`SpaceType.MAIN`), `spaceName`, `fatherSpace_Ref` |
| `Game.dll` | `LubanDatas.TbStrConfig` | `NPC_DAO_ALLY_TRACE_UNAVAILABLE` |
| `Game.dll` | `LubanDatas.data.L10nText` | `Value`, `GetText(string)` (`"zh-Hant"`, `"zh-Hans"`, `"en-US"`) |
| `Game.dll` | `Game.Model.GameStoreManager` / `GameWorldModel` | `CurrentGameWorld`, `IterNpcModels(bool)`, `IsStaticNpcKilled(TbNpcBaseCfgId)`, `GetNpc(TbNpcBaseCfgId, bool)` |
| `Game.dll` | `Game.Model.NpcModel` / `LubanDatas.NpcBaseCfg` | `NpcCfgId`, `NpcName`, `IsWorldActive`, `WorldStatus` (`WorldEntityStatus.Retired`), `Intimacy`, `NpcBaseConfig` (`isPet`, `can_open_detail_panel`, `npcName`), `CurrentSpace`, `Talent.Slots` (`TalentId.Value`) |
| `Game.dll` | `Game.Model.SpaceModel` | `SpaceId.Value`, `IsWorldActive` |
| `Game.dll` | `Game.WorldNpcSearchUtils` | `TryGetNpcRealmId(NpcModel, out TbCultivateRealmId)`, `TryGetNpcLayerId(NpcModel, NpcBaseCfg, out TbCultivateLayerId)` |
| `Game.dll` | `Game.LocalizationManager` | `Instance.CurrentLanguage` |
| `Game.dll` | `Game.PausePanel` / `CommonTabCellData` | `RefreshVisibleTabs`, `OnTabChange`, `OnShow`, `OnHide`, `Update`, `OnBtnClickBack`, `ClosePausePanel()`, `ChangeToTabIndex(int)`, `HideCachedChildPanel(BaseUI)`, `RefreshItemTopBarVisibility(Nullable<PanelId>)`, `_visibleTabPanelIds`, `_activeChildPanel`, `_lastTabIndex`, `NativeFieldInfoPtr_m_SingleTabPanelId`, `TabBar.EnableBindKey(bool, bool)`, `ContentRoot`, `CommonTabCellData` (`Desc`, `Index`, `IsSelected`) |
| `Game.dll` | `Game.UIManager` | `Instance.IsPanelShowing(PanelId)` (`BattleHudPanel`, `PausePanel`, `NpcDetailPanel`), `Instance.ShowPanelById(...)` |
| `Game.dll` | `Game.NpcDetailPanel` | `SetDaoAllyData(TbNpcBaseCfgId)`, `OnShow`, `OnHide` |
| `Game.dll` | `Game.NpcRelationManager` | `Instance.GetDaoAllies()`, `Instance.IsDaoAlly(TbNpcBaseCfgId)`, `Instance.TryRemoveDaoAlly(TbNpcBaseCfgId, out NpcDaoAllyFailure)` |
| `Game.dll` | `Game.MessageTipManager` | `Instance.ShowTipRaw(string, MsgTipSource.Default)` |
| `Game.dll` | `Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyViewModel` | `Selected`, `DetailsFor`, `VisitFor`, `RemoveFor`, `DetailRequested`, `VisitRequested`, `RemoveRequested`, `CloseRequested` |
| `Game.dll` | `Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel` | `m_Ids`, `m_Index`, `SelectionRequested`, `Previous()`, `Next()`, `PreviousDisabled`, `NextDisabled` |
| `Game.dll` | `Game.UI.UPFLogic.NpcDaoAlly.DaoAllyItem` | `new DaoAllyItem(NpcModel)` (`Id`, `Name`, `OnDetails`, `OnVisit`, `OnRemove`) |
| `Game.dll` | `Game.UI.UPFLogic.NpcDaoAlly.NpcTalentCardViewModel` | `ToQualityColorHex(int)` |
| `Game.dll` | `Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyPresentation` | `ResolveVisitLocation(SpaceModel)`, `CreateRemoveConfirmation(string)`, `ShowFailure(NpcDaoAllyFailure)` |
| `Game.dll` | `Game.UI.UPFLogic.Common.CommonConfirm.CommonConfirm` | `Show(CommonConfirmViewModel)` (`ConfirmRequested`) |
| `Game.dll` | `Game.UI.UPFLogic.SpaceMap.TrackingTargetNavigator` | `Navigate(QuestTrackingTarget, string)` (`TrackingTargetType.Npc`, `TrackingTargetNavigationResult.Failed`) |
| `A1ResourceSystem.dll` | `Game.GameResourceManager` / `AssetHandleWrap` | `Instance.LoadResAsync<GameObject>("Assets/Res/GUI/Prefabs/UPF/NpcDaoAlly/NpcDaoAllyPanel.prefab", Action<AssetHandleWrap>, 0u)`, `AssetObject`, `UseOnce()`, `UnUse()` |
| `A1.UPF.Runtime.dll` | `A1.UPF.Runtime.Binding.UPFViewBase` / `UPFViewCall` / `UPFViewDef` / `ItemsPresenter` | `Configure(new UPFViewCall(), new UPFViewDef())`, `SetDataContext(object)`, `SetRuntimeContext(object, UPFViewBase, object)`, `RefreshBindings()`, `Def.dataContextTypeName`, `Def.templatePresenters`, `ItemsPresenter._templateEntries` |
| `A1GUI.dll` | `Atom.UI.Runtime.Components.UILayoutElement` | `IgnoreLayout` |
| `Unity.InputSystem.dll` | `UnityEngine.InputSystem.Keyboard` | `Keyboard.current[Key]`, `Keyboard.current.escapeKey.wasPressedThisFrame` |
| `Unity.TextMeshPro.dll` | `TMPro` | `TMP_Text`, `TMP_FontAsset`, `TextMeshProUGUI`, `TMP_InputField` |

### HarmonyX Hooks (`src/Patches.cs`)

All 15 `[HarmonyPatch]` classes registered by `harmony.PatchAll(typeof(Plugin).Assembly)`:

| Patch Class | Target Method | Kind | Behavior |
| :--- | :--- | :--- | :--- |
| `PausePanelRefreshVisibleTabsPatch` | `PausePanel.RefreshVisibleTabs` | `Postfix` | Skips single-tab modals (`Il2CppSafe.HasSingleTabPanel`); inserts `(PanelId)901529` / `"尋才"` after `PanelId.NpcDaoAllyPanel` (or at the end), reindexes `mainTab`, and stores `TabIndex` in `PauseTabState`. |
| `PausePanelOnTabChangePatch` | `PausePanel.OnTabChange` | `Prefix` | When switching to `尋才`: hides `_activeChildPanel`, calls `RefreshItemTopBarVisibility(PanelId.NpcDaoAllyPanel)`, updates `_lastTabIndex`, shows `TalentSearchTabView`, and returns `false`. When switching to any other tab: hides `TalentSearchTabView` and returns `true`. |
| `PausePanelOnShowPatch` | `PausePanel.OnShow` | `Postfix` | If `Plugin.PendingOpenTalentSearchOnShow` is `true`, resets the flag and calls `Plugin.SelectTalentSearchTab(__instance)`. |
| `PausePanelOnHidePatch` | `PausePanel.OnHide` | `Postfix` | Calls `Plugin.HideTabViewFor(__instance)` to hide `TalentSearchTabView` and restore `TabBar.EnableBindKey(true, true)`. |
| `PausePanelUpdatePatch` | `PausePanel.Update` | `Prefix` | While `TalentSearchTabView.IsVisible`: calls `view.Tick()`, toggles `TabBar.EnableBindKey` based on `view.IsAnyInputFocused()`, and consumes `ESC` via `view.HandleEscape()` (returning `false` if handled). |
| `PausePanelOnBtnClickBackPatch` | `PausePanel.OnBtnClickBack` | `Prefix` | Calls `view.HandleEscape()` when `TalentSearchTabView.IsVisible`; returns `false` if a popup or input consumed `ESC`. |
| `NpcRelationManagerGetDaoAlliesPatch` | `NpcRelationManager.GetDaoAllies` | `Prefix` | When `Plugin.ActiveDetailSessionIds != null && Plugin.InDetailSetDaoAllyData`, returns `ActiveDetailSessionIds.Cast<IReadOnlyList<TbNpcBaseCfgId>>()` and skips the original method. |
| `NpcDetailPanelSetDaoAllyDataPatch` | `NpcDetailPanel.SetDaoAllyData` | `Prefix` / `Finalizer` | Sets `Plugin.InDetailSetDaoAllyData = true` while `SetDaoAllyData` runs during an active `尋才` detail session, resetting it in the finalizer. |
| `GameWorldModelGetNpcDetailPatch` | `GameWorldModel.GetNpc(TbNpcBaseCfgId, bool)` | `Prefix` | Forces `includeInactive = true` strictly while `Plugin.InDetailSetDaoAllyData` is `true` so unactivated search matches stay in the detail pager. |
| `NpcDaoAllyDetailPreviousLoopPatch` | `NpcDaoAllyDetailViewModel.Previous` | `Prefix` | Wraps `(m_Index - 1 + count) % count` and invokes `SelectionRequested` under `InDetailSetDaoAllyData = true` for circular search-result paging. |
| `NpcDaoAllyDetailNextLoopPatch` | `NpcDaoAllyDetailViewModel.Next` | `Prefix` | Wraps `(m_Index + 1) % count` and invokes `SelectionRequested` under `InDetailSetDaoAllyData = true` for circular search-result paging. |
| `NpcDaoAllyDetailPrevDisabledPatch` | `NpcDaoAllyDetailViewModel.get_PreviousDisabled` | `Postfix` | Returns `false` when `ActiveDetailSessionIds != null` and `m_Ids.Count > 1` so `上一位` stays enabled at index `0`. |
| `NpcDaoAllyDetailNextDisabledPatch` | `NpcDaoAllyDetailViewModel.get_NextDisabled` | `Postfix` | Returns `false` when `ActiveDetailSessionIds != null` and `m_Ids.Count > 1` so `下一位` stays enabled at the last index. |
| `NpcDetailPanelOnShowPatch` | `NpcDetailPanel.OnShow` | `Postfix` | Calls `Plugin.SyncAllDetailOverlayCoverage(true)` to hide `MainColumn` while leaving the parchment `Background` behind `NpcDetailPanel`. |
| `NpcDetailPanelOnHidePatch` | `NpcDetailPanel.OnHide` | `Postfix` | Clears `ActiveDetailSessionIds` / `InDetailSetDaoAllyData` and calls `Plugin.SyncAllDetailOverlayCoverage(false)` to restore `MainColumn`. |

### IL2CPP & Build Constraints

- **Native-offset `Il2CppSystem.Nullable<T>` reads (`src/Il2CppSafe.cs`):** `Il2CppSafe.IsTalentPreviewOnly` and `Il2CppSafe.HasSingleTabPanel` resolve `NativeFieldInfoPtr__preview_only_k__BackingField` and `NativeFieldInfoPtr_m_SingleTabPanelId` via `IL2CPP.il2cpp_field_get_offset`, reading byte `+0` (`hasValue`) and byte `+1` (`value`) with `Marshal.ReadByte` instead of calling managed `Nullable<T>` property getters.
- **Explicit IL2CPP `IEnumerator` and interface casts (`src/NpcTalentIndex.cs`, `src/Patches.cs`, `src/TalentSearchTabView.cs`):** `world.IterNpcModels(...).GetEnumerator()` casts to `Il2CppSystem.Collections.IEnumerator` for `MoveNext()` and `TryCast<Il2CppSystem.IDisposable>()` for disposal. `Il2CppSystem.Collections.Generic.List<TbNpcBaseCfgId>` passed to `NpcRelationManager.GetDaoAllies` uses `.Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<TbNpcBaseCfgId>>()`. Delegates use `DelegateSupport.ConvertDelegate<...>(...)`.
- **C# 5 syntax for `csc.exe` fallback (`scripts/build.ps1`, `src/*.cs`):** When `dotnet` SDK is absent (or `-ForceCsc` is specified), `build.ps1` compiles with `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (`/nostdlib /noconfig`) against `<GameDir>\dotnet\` and `<GameDir>\BepInEx\interop\`, requiring C# 5 compatible syntax (`string.Format`, anonymous `delegate`s, pre-declared `out` variables). `Mono.Cecil` (`Get-SanitizedRef`) strips self-referencing `AssemblyRef` entries from interop DLLs (such as `UnityEngine.CoreModule.dll`) into `src\obj\csc-refs\` to prevent `CS0008`.
- **Atom UI layout opt-out (`src/UiFactory.cs`):** `UiFactory.MarkIgnoreAtomLayout` adds `Atom.UI.Runtime.Components.UILayoutElement` with `IgnoreLayout = true` on `NpcTalentSearch_TabRoot` and `MainColumn` so Atom's `UILayout` does not override anchors/offsets. Checkboxes draw an inner `RectTransform` square (`InnerMark`) rather than a Unicode checkmark glyph.
- **Deterministic PE stamping (`scripts/build.ps1`, `src/NpcTalentSearch.csproj`):** `NpcTalentSearch.csproj` enables `<Deterministic>true</Deterministic>`. `build.ps1` runs `Set-DeterministicPe` on `workshop\NpcTalentSearch.dll`, zeroing PE `TimeDateStamp` and the `.NET #GUID` MVID stream, hashing the file bytes with SHA-256, and writing hash bytes `0..3` to `TimeDateStamp` and `4..19` to `#GUID` MVID.

---

## File Structure & Purpose

```text
mods/npc-talent-search/
├── README.md                              # Developer & agent reference
├── scripts/
│   ├── build.ps1                          # Compiles src/ into workshop/NpcTalentSearch.dll + Set-DeterministicPe
│   ├── release.bat                        # Interactive Steam Workshop initial release wrapper
│   ├── release.ps1                        # Build, validate workshop/, generate workshop.vdf, run steamcmd, save .env
│   ├── update.bat                         # Interactive Steam Workshop update wrapper (reads .env)
│   └── update.ps1                         # Loads .env defaults and runs release.ps1 -RequireExistingId
├── src/
│   ├── Il2CppSafe.cs                      # Native-offset Nullable<T> readers + multi-locale L10nText search blobs
│   ├── NpcTalentIndex.cs                  # Live world NPC/talent indexer, space-to-town resolver, filter & sort engine
│   ├── NpcTalentSearch.csproj             # .NET 6.0 BepInEx 6 IL2CPP project definition
│   ├── Patches.cs                         # 15 [HarmonyPatch] classes on PausePanel, NpcRelationManager, NpcDetailPanel, GameWorldModel
│   ├── Plugin.cs                          # BasePlugin entry, .cfg bindings, PatchAll, PauseTabState, HotkeyRunner
│   ├── SearchQuery.cs                     # NpcSortMode enum and SearchQuery state container
│   ├── TalentSearchTabView.cs             # Standalone 尋才 UI controller, AllyCard pool, popups, paging, card actions
│   ├── UiFactory.cs                       # UiStyle capture + uGUI/TMP/Scrollbar/GridScrollView builder helpers
│   └── obj/csc-refs/                      # (Generated, git-ignored) Mono.Cecil sanitized interop DLL cache for csc.exe
└── workshop/
    ├── NpcTalentSearch.dll                # Compiled plugin DLL uploaded to Steam Workshop
    ├── common.ps1                         # Steam path + appmanifest_4209920.acf locator and WorldApart.exe guards
    ├── install.ps1                        # Copies NpcTalentSearch.dll to <GameDir>\BepInEx\plugins\NpcTalentSearch\
    ├── uninstall.ps1                      # Removes installed DLL, empty plugin folder, and .cfg file
    ├── preview.jpg                        # 16:9 Steam Workshop cover image (< 1 MB)
    ├── workshop_description.txt           # Traditional Chinese Steam Workshop description embedded into workshop.vdf
    ├── 使用說明.txt                        # Traditional Chinese offline subscriber install & config guide
    ├── 安裝.bat                            # UTF-8 batch launcher for install.ps1
    └── 卸載.bat                            # UTF-8 batch launcher for uninstall.ps1
```

| Path | Purpose |
| :--- | :--- |
| `src/Plugin.cs` | Defines `Plugin` (`Guid`, `PluginName`, `PluginVersion`), binds 5 `.cfg` entries, invokes `Harmony.PatchAll`, manages `PauseTabState`, polls `ToggleHotkey` via `HotkeyRunner`, and stores `ActiveDetailSessionIds` / `InDetailSetDaoAllyData`. |
| `src/Patches.cs` | Implements all 15 `[HarmonyPatch]` classes hooking `PausePanel`, `NpcRelationManager`, `NpcDetailPanel`, `GameWorldModel`, and `NpcDaoAllyDetailViewModel`. |
| `src/TalentSearchTabView.cs` | Extracts `allyRow_Template1` (`AllyCard`) and parchment sprite from `NpcDaoAllyPanel.prefab`, builds `MainColumn` (`TopNavbarSpacer`, `FilterBar`, 5-column `CardScrollView` pool, `PaginationBar`) + popups, binds `DaoAllyItem`, hides non-ally `remove` buttons on bind, and handles `詳情`, `拜訪`, and `解除`. |
| `src/NpcTalentIndex.cs` | Indexes `ConfigManager.T` (`TbNpcTalent`, `TbTown`, `TbSpace`) and `GameStoreManager.CurrentGameWorld.IterNpcModels`, filters by town/talent/name, and sorts by realm, talent quality, or intimacy. |
| `src/SearchQuery.cs` | Defines `NpcSortMode` (`RealmDesc`, `TalentQualityDesc`, `IntimacyDesc`) and `SearchQuery` (`SelectedTownKey`, `SelectedTalentIds`, `MatchAllTalents`, `IncludeUnactivated`, `NpcNameQuery`, `SortMode`, `PageIndex`, `HasActiveFilter()`). |
| `src/UiFactory.cs` | Captures `TMP_FontAsset` / material (`UiStyle`) and constructs uGUI rects, backgrounds, borders, buttons, checkboxes, `TMP_InputField`, `ScrollRect` + vertical `Scrollbar`, `CreateGridScrollView`, and `UILayoutElement.IgnoreLayout = true`. |
| `src/Il2CppSafe.cs` | Reads `Nullable<bool>` / `Nullable<PanelId>` native memory offsets (`IL2CPP.il2cpp_field_get_offset`) and builds lowercase `zh-Hant` / `zh-Hans` / `en-US` `L10nText` search strings. |
| `src/NpcTalentSearch.csproj` | `.NET 6.0` SDK project targeting BepInEx 6 IL2CPP and `GameDir` interop assemblies (`<Private>false</Private>`). |
| `scripts/build.ps1` | Compiles `src/*.cs` via `dotnet build` or `csc.exe` (with `Mono.Cecil` ref sanitization into `src/obj/csc-refs/`) and applies `Set-DeterministicPe` to `workshop/NpcTalentSearch.dll`. |
| `scripts/release.ps1` | Runs `build.ps1`, verifies `workshop/` contents and `preview.jpg` (`<= 1024 KB`), writes `workshop.vdf`, executes `steamcmd +workshop_build_item`, and writes `.env`. |
| `scripts/release.bat` | Interactive batch prompt wrapper for `scripts/release.ps1`. |
| `scripts/update.ps1` | Reads `.env` (`APP_ID`, `PUBLISHED_FILE_ID`, `STEAMCMD_PATH`, `GAME_DIR`, `VISIBILITY`, `PREVIEW_FILE`) and invokes `release.ps1 -RequireExistingId`. |
| `scripts/update.bat` | Interactive batch prompt wrapper prefilled from `.env` calling `scripts/update.ps1`. |
| `workshop/NpcTalentSearch.dll` | Built `.NET 6` BepInEx 6 IL2CPP plugin binary distributed in `workshop/`. |
| `workshop/common.ps1` | Resolves `WorldApart.exe` directory via Steam registry/VDF (`appmanifest_4209920.acf`) and checks that `WorldApart` is not running. |
| `workshop/install.ps1` | Checks `BepInEx\core\BepInEx.Unity.IL2CPP.dll` and copies `NpcTalentSearch.dll` into `<GameDir>\BepInEx\plugins\NpcTalentSearch\`. |
| `workshop/uninstall.ps1` | Deletes `<GameDir>\BepInEx\plugins\NpcTalentSearch\NpcTalentSearch.dll`, removes empty `NpcTalentSearch` directory, and deletes `com.local.buwenfanchen.npctalentsearch.cfg`. |
| `workshop/安裝.bat` | Runs `install.ps1` with `chcp 65001` and `-ExecutionPolicy Bypass`. |
| `workshop/卸載.bat` | Runs `uninstall.ps1` with `chcp 65001` and `-ExecutionPolicy Bypass`. |
| `workshop/preview.jpg` | 16:9 Traditional Chinese cover image (`< 1 MB`) for Steam Workshop. |
| `workshop/workshop_description.txt` | Traditional Chinese Steam Workshop item description read by `scripts/release.ps1`. |
| `workshop/使用說明.txt` | Traditional Chinese subscriber documentation bundled inside `workshop/`. |

---

## Configuration, Build, Local Install & Workshop Release

### Configuration (`<GameDir>\BepInEx\config\com.local.buwenfanchen.npctalentsearch.cfg`)

Generated on first launch by `Plugin.Load()`:

| Section | Key | Type | Default | Valid Range / Behavior |
| :--- | :--- | :--- | :--- | :--- |
| `General` | `ToggleHotkey` | `string` | `F7` | `UnityEngine.InputSystem.Key` / `UnityEngine.KeyCode` name, or `None` to disable; invalid values fall back to `F7`. |
| `General` | `PageSize` | `int` | `25` | Clamped to `5`–`120` in `Plugin.GetPageSize()`; native grid renders 5 columns per row. |
| `General` | `DefaultIncludeUnactivated` | `bool` | `true` | Initial checked state of `含未激活修士` on view creation and after `重置`. |
| `General` | `IncludePreviewOnlyTalents` | `bool` | `false` | When `true`, includes `TbNpcTalent` rows whose native `_preview_only_k__BackingField` has value `true`. |
| `Debug` | `EnableDebugLayoutLog` | `bool` | `false` | When `true`, logs extracted `AllyCard` template name, native card dimensions, and background sprite name once to `BepInEx\LogOutput.log`. |

### Build

```powershell
# Build workshop\NpcTalentSearch.dll (auto-selects dotnet SDK or csc.exe fallback)
powershell -NoProfile -ExecutionPolicy Bypass -File mods\npc-talent-search\scripts\build.ps1

# Optional flags: custom game directory or force csc.exe fallback
powershell -NoProfile -ExecutionPolicy Bypass -File mods\npc-talent-search\scripts\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\A1" -ForceCsc
```

### Local Install & Uninstall

```bat
REM Close WorldApart.exe first, then install to <GameDir>\BepInEx\plugins\NpcTalentSearch\
mods\npc-talent-search\workshop\安裝.bat

REM Uninstall plugin DLL and .cfg
mods\npc-talent-search\workshop\卸載.bat
```

### Debug Logging

1. Set `EnableDebugLayoutLog = true` under `[Debug]` in `<GameDir>\BepInEx\config\com.local.buwenfanchen.npctalentsearch.cfg`.
2. Launch `WorldApart.exe`, open the `尋才` tab, and inspect `<GameDir>\BepInEx\LogOutput.log` for `Hooked: ...`, `NPC Talent Search v1.0.0 loaded (...)`, and cloned hierarchy dump lines.

### Steam Workshop Release & Update

```bat
REM Initial publish (writes git-ignored .env and workshop.vdf; default visibility 2 = Hidden)
mods\npc-talent-search\scripts\release.bat

REM Update existing Workshop item (reads .env, passes -RequireExistingId)
mods\npc-talent-search\scripts\update.bat
```
