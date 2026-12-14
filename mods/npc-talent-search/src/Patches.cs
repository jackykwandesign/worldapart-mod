using System;
using Game;
using HarmonyLib;
using LubanDatas;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NpcTalentSearch
{
    // 1. Appends our standalone 「尋才」 tab right next to 「同道」 in PausePanel's top navbar
    //    (or at the end of the navbar before vanilla 同道 unlocks).
    [HarmonyPatch(typeof(PausePanel), "RefreshVisibleTabs")]
    internal static class PausePanelRefreshVisibleTabsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PausePanel __instance, Il2CppSystem.Collections.Generic.List<CommonTabCellData> mainTab)
        {
            if (__instance == null || mainTab == null) return;
            try
            {
                // Do not inject into single-tab modal openings where the top navbar is hidden.
                if (Il2CppSafe.HasSingleTabPanel(__instance)) return;

                Il2CppSystem.Collections.Generic.List<PanelId> visibleIds = __instance._visibleTabPanelIds;
                if (visibleIds == null) return;

                // Avoid duplicate insertion if RefreshVisibleTabs is called repeatedly.
                for (int i = 0; i < visibleIds.Count; i++)
                {
                    if (visibleIds[i] == Plugin.TalentSearchTabPanelId)
                    {
                        Plugin.PauseTabState existing = Plugin.GetOrCreatePauseState(__instance);
                        if (existing != null) existing.TabIndex = i;
                        return;
                    }
                }

                // Place right after 同道 (NpcDaoAllyPanel) if present, otherwise append to the end.
                int insertIdx = visibleIds.Count;
                for (int i = 0; i < visibleIds.Count; i++)
                {
                    if (visibleIds[i] == PanelId.NpcDaoAllyPanel)
                    {
                        insertIdx = i + 1;
                        break;
                    }
                }

                CommonTabCellData tabData = new CommonTabCellData();
                tabData.Desc = Plugin.TalentSearchTabTitle;
                tabData.Index = insertIdx;
                tabData.IsSelected = false;

                if (insertIdx >= visibleIds.Count)
                {
                    visibleIds.Add(Plugin.TalentSearchTabPanelId);
                    mainTab.Add(tabData);
                }
                else
                {
                    visibleIds.Insert(insertIdx, Plugin.TalentSearchTabPanelId);
                    mainTab.Insert(insertIdx, tabData);
                    for (int i = 0; i < mainTab.Count; i++)
                    {
                        if (mainTab[i] != null) mainTab[i].Index = i;
                    }
                }

                Plugin.PauseTabState state = Plugin.GetOrCreatePauseState(__instance);
                if (state != null) state.TabIndex = insertIdx;
            }
            catch (Exception ex)
            {
                if (Plugin.LogSource != null) Plugin.LogSource.LogError("RefreshVisibleTabs Postfix failed: " + ex);
            }
        }
    }

    // 2. Clean standalone tab swap:
    //    - Switching TO 「尋才」 hides the active vanilla tab and shows our standalone TalentSearchTabView.
    //    - Switching AWAY from 「尋才」 hides TalentSearchTabView and lets vanilla OnTabChange run untouched.
    [HarmonyPatch(typeof(PausePanel), "OnTabChange")]
    internal static class PausePanelOnTabChangePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(PausePanel __instance, int index, int lastIndex)
        {
            if (__instance == null) return true;
            try
            {
                if (Plugin.IsTalentSearchTabIndex(__instance, index))
                {
                    if (__instance._activeChildPanel != null)
                    {
                        PausePanel.HideCachedChildPanel(__instance._activeChildPanel);
                        __instance._activeChildPanel = null;
                    }

                    try
                    {
                        __instance.RefreshItemTopBarVisibility(
                            new Il2CppSystem.Nullable<PanelId>(PanelId.NpcDaoAllyPanel));
                    }
                    catch { }

                    __instance._lastTabIndex = index;

                    TalentSearchTabView view = Plugin.GetOrCreateTabView(__instance);
                    if (view != null)
                    {
                        view.Show();
                    }
                    return false;
                }

                // Leaving 「尋才」 for any vanilla tab (including 同道): simply hide our standalone view.
                Plugin.HideTabViewFor(__instance);
                return true;
            }
            catch (Exception ex)
            {
                if (Plugin.LogSource != null) Plugin.LogSource.LogError("OnTabChange Prefix failed: " + ex);
                return true;
            }
        }
    }

    // 3a. Selects 「尋才」 immediately when PausePanel was opened via the global hotkey (F7).
    [HarmonyPatch(typeof(PausePanel), "OnShow")]
    internal static class PausePanelOnShowPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PausePanel __instance)
        {
            if (__instance == null) return;
            if (Plugin.PendingOpenTalentSearchOnShow)
            {
                Plugin.PendingOpenTalentSearchOnShow = false;
                Plugin.SelectTalentSearchTab(__instance);
            }
        }
    }

    // 3b. Hides our standalone tab cleanly whenever PausePanel closes.
    [HarmonyPatch(typeof(PausePanel), "OnHide")]
    internal static class PausePanelOnHidePatch
    {
        [HarmonyPostfix]
        private static void Postfix(PausePanel __instance)
        {
            Plugin.HideTabViewFor(__instance);
        }
    }

    // 3c. Ticks search input debounce, guards Q/E tab hotkeys while typing,
    //     and intercepts first ESC to close open dropdowns or blur search input.
    [HarmonyPatch(typeof(PausePanel), "Update")]
    internal static class PausePanelUpdatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(PausePanel __instance)
        {
            if (__instance == null) return true;
            Plugin.PauseTabState state = Plugin.GetOrCreatePauseState(__instance);
            if (state == null || state.View == null || !state.View.IsVisible)
            {
                if (state != null && state.SuppressedTabBarKeys && __instance.TabBar != null)
                {
                    state.SuppressedTabBarKeys = false;
                    try { __instance.TabBar.EnableBindKey(true, true); } catch { }
                }
                return true;
            }

            state.View.Tick();

            bool inputFocused = state.View.IsAnyInputFocused();
            if (__instance.TabBar != null)
            {
                if (inputFocused && !state.SuppressedTabBarKeys)
                {
                    state.SuppressedTabBarKeys = true;
                    try { __instance.TabBar.EnableBindKey(false, false); } catch { }
                }
                else if (!inputFocused && state.SuppressedTabBarKeys)
                {
                    state.SuppressedTabBarKeys = false;
                    try { __instance.TabBar.EnableBindKey(true, true); } catch { }
                }
            }

            if (WasEscapePressedThisFrame() && state.View.HandleEscape())
            {
                return false;
            }

            return true;
        }

        private static bool WasEscapePressedThisFrame()
        {
            try
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.escapeKey != null && kb.escapeKey.wasPressedThisFrame) return true;
            }
            catch { }

            try
            {
                if (Input.GetKeyDown(KeyCode.Escape)) return true;
            }
            catch { }

            return false;
        }
    }

    // 3d. Intercepts PausePanel's back button / ESC shortcut if our popup or search input consumes ESC first.
    [HarmonyPatch(typeof(PausePanel), "OnBtnClickBack")]
    internal static class PausePanelOnBtnClickBackPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(PausePanel __instance)
        {
            TalentSearchTabView view = Plugin.TryGetTabView(__instance);
            if (view != null && view.IsVisible && view.HandleEscape())
            {
                return false;
            }
            return true;
        }
    }

    // 4a. Scoped override while an NpcDetailPanel session opened from 「尋才」 is active:
    //     supplies our full filtered search results list so NpcDetailPanel opens even with 0 Dao Allies
    //     and 上一位 / 下一位 iterates through the exact search results.
    [HarmonyPatch(typeof(NpcRelationManager), "GetDaoAllies")]
    internal static class NpcRelationManagerGetDaoAlliesPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(ref Il2CppSystem.Collections.Generic.IReadOnlyList<TbNpcBaseCfgId> __result)
        {
            if (Plugin.ActiveDetailSessionIds != null && Plugin.InDetailSetDaoAllyData)
            {
                __result = Plugin.ActiveDetailSessionIds.Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<TbNpcBaseCfgId>>();
                return false;
            }
            return true;
        }
    }

    // 4b. Marks the synchronous window of NpcDetailPanel.SetDaoAllyData when opened from 「尋才」
    //     so GetDaoAllies() returns our search results and GameWorldModel.GetNpc includes unactivated NPCs.
    [HarmonyPatch(typeof(NpcDetailPanel), "SetDaoAllyData")]
    internal static class NpcDetailPanelSetDaoAllyDataPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            if (Plugin.ActiveDetailSessionIds != null)
            {
                Plugin.InDetailSetDaoAllyData = true;
            }
        }

        [HarmonyFinalizer]
        private static void Finalizer()
        {
            Plugin.InDetailSetDaoAllyData = false;
        }
    }

    // 4c. Allows SetDaoAllyData (strictly during our 「尋才」 session) to resolve unactivated search results
    //     so all N search results appear in the NpcDetailPanel pager (e.g. 8/8 instead of dropping unactivated NPCs).
    [HarmonyPatch(typeof(Game.Model.GameWorldModel), "GetNpc", new Type[] { typeof(TbNpcBaseCfgId), typeof(bool) })]
    internal static class GameWorldModelGetNpcDetailPatch
    {
        [HarmonyPrefix]
        private static void Prefix(ref bool includeInactive)
        {
            if (Plugin.InDetailSetDaoAllyData && Plugin.ActiveDetailSessionIds != null)
            {
                includeInactive = true;
            }
        }
    }

    // 4d. Circular wrap-around looping for 上一位 / 下一位 in NpcDetailPanel when browsing 「尋才」 results.
    [HarmonyPatch(typeof(Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel), "Previous")]
    internal static class NpcDaoAllyDetailPreviousLoopPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel __instance)
        {
            if (Plugin.ActiveDetailSessionIds == null || __instance == null) return true;
            Il2CppSystem.Collections.Generic.List<TbNpcBaseCfgId> ids = __instance.m_Ids;
            if (ids == null || ids.Count <= 1) return true;

            int nextIdx = (__instance.m_Index - 1 + ids.Count) % ids.Count;
            if (__instance.SelectionRequested != null)
            {
                bool prevFlag = Plugin.InDetailSetDaoAllyData;
                Plugin.InDetailSetDaoAllyData = true;
                try
                {
                    __instance.SelectionRequested.Invoke(ids[nextIdx]);
                }
                finally
                {
                    Plugin.InDetailSetDaoAllyData = prevFlag;
                }
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel), "Next")]
    internal static class NpcDaoAllyDetailNextLoopPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel __instance)
        {
            if (Plugin.ActiveDetailSessionIds == null || __instance == null) return true;
            Il2CppSystem.Collections.Generic.List<TbNpcBaseCfgId> ids = __instance.m_Ids;
            if (ids == null || ids.Count <= 1) return true;

            int nextIdx = (__instance.m_Index + 1) % ids.Count;
            if (__instance.SelectionRequested != null)
            {
                bool prevFlag = Plugin.InDetailSetDaoAllyData;
                Plugin.InDetailSetDaoAllyData = true;
                try
                {
                    __instance.SelectionRequested.Invoke(ids[nextIdx]);
                }
                finally
                {
                    Plugin.InDetailSetDaoAllyData = prevFlag;
                }
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel), "get_PreviousDisabled")]
    internal static class NpcDaoAllyDetailPrevDisabledPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel __instance, ref bool __result)
        {
            if (Plugin.ActiveDetailSessionIds != null && __instance != null &&
                __instance.m_Ids != null && __instance.m_Ids.Count > 1)
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel), "get_NextDisabled")]
    internal static class NpcDaoAllyDetailNextDisabledPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Game.UI.UPFLogic.NpcDaoAlly.NpcDaoAllyDetailViewModel __instance, ref bool __result)
        {
            if (Plugin.ActiveDetailSessionIds != null && __instance != null &&
                __instance.m_Ids != null && __instance.m_Ids.Count > 1)
            {
                __result = false;
            }
        }
    }

    // 5. Mirrors vanilla NpcDaoAllyPanel.RefreshAlliesVisibility() when NpcDetailPanel opens or closes:
    //    hides search cards & filter/pagination bars so only the solid parchment backdrop sits behind NpcDetailPanel,
    //    and clears the active search-detail navigation session on OnHide.
    [HarmonyPatch(typeof(NpcDetailPanel), "OnShow")]
    internal static class NpcDetailPanelOnShowPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            Plugin.SyncAllDetailOverlayCoverage(true);
        }
    }

    [HarmonyPatch(typeof(NpcDetailPanel), "OnHide")]
    internal static class NpcDetailPanelOnHidePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            Plugin.ActiveDetailSessionIds = null;
            Plugin.InDetailSetDaoAllyData = false;
            Plugin.SyncAllDetailOverlayCoverage(false);
        }
    }
}
