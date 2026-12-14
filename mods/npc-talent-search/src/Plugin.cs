using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Game;
using HarmonyLib;
using Il2CppInterop.Runtime;
using LubanDatas;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NpcTalentSearch
{
    [BepInPlugin(Guid, PluginName, PluginVersion)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.local.buwenfanchen.npctalentsearch";
        public const string PluginName = "NPC Talent Search";
        public const string PluginVersion = "1.0.0";

        // Synthetic PanelId sentinel appended to PausePanel._visibleTabPanelIds for our standalone 尋才 tab.
        internal const PanelId TalentSearchTabPanelId = (PanelId)901529;
        internal const string TalentSearchTabTitle = "尋才";

        internal static ManualLogSource LogSource;

        internal static ConfigEntry<string> ToggleHotkey;
        internal static ConfigEntry<int> PageSize;
        internal static ConfigEntry<bool> DefaultIncludeUnactivated;
        internal static ConfigEntry<bool> IncludePreviewOnlyTalents;
        internal static ConfigEntry<bool> EnableDebugLayoutLog;

        // Active for the lifetime of an NpcDetailPanel session opened from 尋才 (cleared on NpcDetailPanel.OnHide).
        internal static Il2CppSystem.Collections.Generic.List<TbNpcBaseCfgId> ActiveDetailSessionIds;
        // Scoped flag active only while NpcDetailPanel.SetDaoAllyData executes so unactivated search hits are retained.
        internal static bool InDetailSetDaoAllyData;
        internal static bool PendingOpenTalentSearchOnShow;

        private static readonly Dictionary<int, PauseTabState> PauseStates = new Dictionary<int, PauseTabState>();
        private static Key _parsedInputKey = Key.F7;
        private static KeyCode _parsedLegacyKey = KeyCode.F7;
        private static bool _hotkeyEnabled = true;

        public override void Load()
        {
            LogSource = Log;

            ToggleHotkey = Config.Bind("General", "ToggleHotkey", "F7",
                "Global hotkey to open or close the NPC Talent Search tab (e.g. F7, F8, T; set to None to disable).");
            PageSize = Config.Bind("General", "PageSize", 25,
                "Number of NPC cards displayed per page (native grid is 5 columns wide; multiples of 5 such as 20, 25, or 30 recommended).");
            DefaultIncludeUnactivated = Config.Bind("General", "DefaultIncludeUnactivated", true,
                "Initial checked state of the 'Include Unactivated NPCs' checkbox inside the search panel.");
            IncludePreviewOnlyTalents = Config.Bind("General", "IncludePreviewOnlyTalents", false,
                "When true, includes unimplemented placeholder talents (preview_only) in the talent filter list.");
            EnableDebugLayoutLog = Config.Bind("Debug", "EnableDebugLayoutLog", false,
                "When true, logs the cloned NpcDaoAllyPanel prefab hierarchy once to BepInEx LogOutput.log.");

            ParseHotkeyConfig();

            Harmony harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);

            int patchedCount = 0;
            foreach (MethodBase m in harmony.GetPatchedMethods())
            {
                patchedCount++;
                Log.LogInfo(string.Format("Hooked: {0}.{1}",
                    m.DeclaringType != null ? m.DeclaringType.FullName : "?", m.Name));
            }
            if (patchedCount == 0)
            {
                Log.LogError("WARNING: 0 methods were patched by Harmony!");
            }

            try
            {
                AddComponent<HotkeyRunner>();
            }
            catch (Exception ex)
            {
                Log.LogError("Failed to register HotkeyRunner component: " + ex);
            }

            Log.LogInfo(string.Format("{0} v{1} loaded (Hotkey={2}, PageSize={3}, DefaultIncludeUnactivated={4}, Hooks={5}).",
                PluginName, PluginVersion, ToggleHotkey.Value, GetPageSize(), GetDefaultIncludeUnactivated(), patchedCount));
        }

        internal static int GetPageSize()
        {
            int val = PageSize != null ? PageSize.Value : 25;
            if (val < 5) return 5;
            if (val > 120) return 120;
            return val;
        }

        internal static void SyncAllDetailOverlayCoverage(bool? forceCovered)
        {
            foreach (KeyValuePair<int, PauseTabState> kv in PauseStates)
            {
                if (kv.Value != null && kv.Value.View != null && kv.Value.View.IsVisible)
                {
                    kv.Value.View.SyncDetailOverlayCoverage(forceCovered);
                }
            }
        }

        internal static bool GetDefaultIncludeUnactivated()
        {
            return DefaultIncludeUnactivated == null || DefaultIncludeUnactivated.Value;
        }

        private static void ParseHotkeyConfig()
        {
            string raw = ToggleHotkey != null && ToggleHotkey.Value != null
                ? ToggleHotkey.Value.Trim()
                : "F7";

            if (string.IsNullOrEmpty(raw) || string.Equals(raw, "None", StringComparison.OrdinalIgnoreCase))
            {
                _hotkeyEnabled = false;
                return;
            }

            bool matched = false;
            try
            {
                Key parsed;
                if (Enum.TryParse<Key>(raw, true, out parsed) && parsed != Key.None)
                {
                    _parsedInputKey = parsed;
                    matched = true;
                }
            }
            catch { }

            try
            {
                KeyCode legacy;
                if (Enum.TryParse<KeyCode>(raw, true, out legacy) && legacy != KeyCode.None)
                {
                    _parsedLegacyKey = legacy;
                    matched = true;
                }
            }
            catch { }

            if (!matched)
            {
                _parsedInputKey = Key.F7;
                _parsedLegacyKey = KeyCode.F7;
                if (LogSource != null)
                    LogSource.LogWarning(string.Format("Invalid ToggleHotkey '{0}'; falling back to F7.", raw));
            }
            _hotkeyEnabled = true;
        }

        internal static PauseTabState GetOrCreatePauseState(PausePanel panel)
        {
            if (panel == null) return null;
            int id = panel.GetInstanceID();
            PauseTabState state;
            if (!PauseStates.TryGetValue(id, out state))
            {
                state = new PauseTabState();
                state.Panel = panel;
                state.TabIndex = -1;
                PauseStates[id] = state;
            }
            return state;
        }

        internal static bool IsTalentSearchTabIndex(PausePanel panel, int index)
        {
            if (panel == null || index < 0) return false;
            PauseTabState state;
            if (PauseStates.TryGetValue(panel.GetInstanceID(), out state) && state.TabIndex == index)
                return true;

            try
            {
                Il2CppSystem.Collections.Generic.List<PanelId> ids = panel._visibleTabPanelIds;
                if (ids != null && index < ids.Count && ids[index] == TalentSearchTabPanelId)
                    return true;
            }
            catch { }
            return false;
        }

        internal static TalentSearchTabView GetOrCreateTabView(PausePanel panel)
        {
            PauseTabState state = GetOrCreatePauseState(panel);
            if (state == null) return null;
            if (state.View == null)
            {
                state.View = new TalentSearchTabView(panel);
            }
            return state.View;
        }

        internal static TalentSearchTabView TryGetTabView(PausePanel panel)
        {
            if (panel == null) return null;
            PauseTabState state;
            return PauseStates.TryGetValue(panel.GetInstanceID(), out state) ? state.View : null;
        }

        internal static void HideTabViewFor(PausePanel panel)
        {
            if (panel == null) return;
            PauseTabState state;
            if (PauseStates.TryGetValue(panel.GetInstanceID(), out state))
            {
                if (state.View != null) state.View.Hide();
                if (state.SuppressedTabBarKeys && panel.TabBar != null)
                {
                    state.SuppressedTabBarKeys = false;
                    try { panel.TabBar.EnableBindKey(true, true); } catch { }
                }
            }
        }

        internal static void SelectTalentSearchTab(PausePanel panel)
        {
            if (panel == null) return;
            PauseTabState state;
            int tabIdx = -1;
            if (PauseStates.TryGetValue(panel.GetInstanceID(), out state))
            {
                tabIdx = state.TabIndex;
            }

            if (tabIdx < 0)
            {
                try
                {
                    Il2CppSystem.Collections.Generic.List<PanelId> ids = panel._visibleTabPanelIds;
                    if (ids != null)
                    {
                        for (int i = 0; i < ids.Count; i++)
                        {
                            if (ids[i] == TalentSearchTabPanelId)
                            {
                                tabIdx = i;
                                break;
                            }
                        }
                    }
                }
                catch { }
            }

            if (tabIdx >= 0)
            {
                try
                {
                    panel.ChangeToTabIndex(tabIdx);
                }
                catch (Exception ex)
                {
                    if (LogSource != null) LogSource.LogError("SelectTalentSearchTab failed: " + ex);
                }
            }
        }

        internal static void PollGlobalHotkey()
        {
            if (!_hotkeyEnabled) return;
            if (!WasHotkeyPressedThisFrame()) return;

            try
            {
                if (NpcTalentIndex.GetCurrentWorld() == null) return;
                if (IsAnyTextInputFocusedGlobally()) return;

                UIManager uiMgr = UIManager.Instance;
                if (uiMgr == null) return;

                // Avoid interrupting active combat.
                if (uiMgr.IsPanelShowing(PanelId.BattleHudPanel) != null) return;

                BaseUI pauseBase = uiMgr.IsPanelShowing(PanelId.PausePanel);
                PausePanel pausePanel = pauseBase != null ? pauseBase.TryCast<PausePanel>() : null;
                if (pausePanel != null && pausePanel.gameObject != null && pausePanel.gameObject.activeInHierarchy)
                {
                    TalentSearchTabView view = TryGetTabView(pausePanel);
                    if (view != null && view.IsVisible)
                    {
                        PausePanel.ClosePausePanel();
                    }
                    else
                    {
                        SelectTalentSearchTab(pausePanel);
                    }
                    return;
                }

                // Open PausePanel straight onto our standalone 尋才 tab (works even before vanilla 同道 unlocks).
                PendingOpenTalentSearchOnShow = true;
                uiMgr.ShowPanelById(
                    PanelId.PausePanel,
                    DelegateSupport.ConvertDelegate<Il2CppSystem.Action<BaseUI>>((Action<BaseUI>)delegate(BaseUI shown)
                    {
                        PausePanel pp = shown != null ? shown.TryCast<PausePanel>() : null;
                        if (pp != null && PendingOpenTalentSearchOnShow)
                        {
                            PendingOpenTalentSearchOnShow = false;
                            SelectTalentSearchTab(pp);
                        }
                    }),
                    false,
                    null,
                    null);
            }
            catch (Exception ex)
            {
                PendingOpenTalentSearchOnShow = false;
                if (LogSource != null) LogSource.LogError("ToggleTalentSearchDashboard failed: " + ex);
            }
        }

        private static bool WasHotkeyPressedThisFrame()
        {
            try
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && _parsedInputKey != Key.None)
                {
                    var keyCtrl = kb[_parsedInputKey];
                    if (keyCtrl != null && keyCtrl.wasPressedThisFrame) return true;
                }
            }
            catch { }

            try
            {
                if (_parsedLegacyKey != KeyCode.None && Input.GetKeyDown(_parsedLegacyKey))
                    return true;
            }
            catch { }

            return false;
        }

        private static bool IsAnyTextInputFocusedGlobally()
        {
            try
            {
                EventSystem es = EventSystem.current;
                if (es == null) return false;
                GameObject selected = es.currentSelectedGameObject;
                if (selected == null) return false;

                TMP_InputField tmpInput = selected.GetComponent<TMP_InputField>();
                if (tmpInput != null && tmpInput.isFocused) return true;

                InputField legacyInput = selected.GetComponent<InputField>();
                if (legacyInput != null && legacyInput.isFocused) return true;
            }
            catch { }
            return false;
        }

        internal sealed class PauseTabState
        {
            public PausePanel Panel;
            public int TabIndex;
            public TalentSearchTabView View;
            public bool SuppressedTabBarKeys;
        }

        public sealed class HotkeyRunner : MonoBehaviour
        {
            public HotkeyRunner(IntPtr ptr) : base(ptr) { }

            private void Update()
            {
                Plugin.PollGlobalHotkey();
            }
        }
    }
}
