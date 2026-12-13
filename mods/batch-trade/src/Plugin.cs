using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using Atom.UI.Runtime.Components;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Game;
using HarmonyLib;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BatchTrade
{
    [BepInPlugin(Guid, PluginName, PluginVersion)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.local.buwenfanchen.batchtrade";
        public const string PluginName = "Batch Trade";
        public const string PluginVersion = "1.0.0";

        internal const string BtnNameMinus10 = "BatchTrade_BtnMinus10";
        internal const string BtnNameMinus5 = "BatchTrade_BtnMinus5";
        internal const string BtnNamePlus5 = "BatchTrade_BtnPlus5";
        internal const string BtnNamePlus10 = "BatchTrade_BtnPlus10";
        internal const string ControlRowName = "BatchTrade_ControlRow";

        internal static ManualLogSource LogSource;

        internal static ConfigEntry<int> ShiftStep;
        internal static ConfigEntry<int> CtrlStep;
        internal static ConfigEntry<bool> EnableWindowModifierKeys;
        internal static ConfigEntry<bool> EnableBatchButtons;
        internal static ConfigEntry<bool> EnableQuickTrade;
        internal static ConfigEntry<bool> QuickTradeStoreBuyOnly;

        private static readonly Dictionary<int, PanelUiState> PanelStates = new Dictionary<int, PanelUiState>();
        private static bool _maxCountOffsetResolved;
        private static int _maxCountOffset = -1;

        public override void Load()
        {
            LogSource = Log;

            ShiftStep = Config.Bind("General", "ShiftStep", 5,
                "Quantity step when holding Shift or clicking the -5 / +5 buttons (minimum 1).");
            CtrlStep = Config.Bind("General", "CtrlStep", 10,
                "Quantity step when holding Ctrl or clicking the -10 / +10 buttons (minimum 1).");
            EnableWindowModifierKeys = Config.Bind("WindowBatchTrade", "EnableWindowModifierKeys", true,
                "When true, Shift+Click adds/subtracts ShiftStep and Ctrl+Click adds/subtracts CtrlStep on the original + / - buttons.");
            EnableBatchButtons = Config.Bind("WindowBatchTrade", "EnableBatchButtons", true,
                "When true, replaces the quantity row with a centered row containing -10, -5, +5, +10 buttons.");
            EnableQuickTrade = Config.Bind("QuickTrade", "EnableQuickTrade", true,
                "When true, Shift+Click or Ctrl+Click on items in the trade panel bypasses the quantity popup and moves them directly to/from the cart.");
            QuickTradeStoreBuyOnly = Config.Bind("QuickTrade", "QuickTradeStoreBuyOnly", false,
                "When false, quick trade works for buying, selling, and removing cart items. When true, only applies to buying from the NPC store.");

            Harmony harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);

            int patchedCount = 0;
            foreach (MethodBase m in harmony.GetPatchedMethods())
            {
                patchedCount++;
                Log.LogInfo(string.Format("Hooked: {0}.{1}", m.DeclaringType != null ? m.DeclaringType.FullName : "?", m.Name));
            }
            if (patchedCount == 0)
            {
                Log.LogError("WARNING: 0 methods were patched by Harmony!");
            }

            Log.LogInfo(string.Format("{0} v{1} loaded (ShiftStep={2}, CtrlStep={3}, BatchButtons={4}, QuickTrade={5}, Hooks={6}).",
                PluginName, PluginVersion, GetShiftStep(), GetCtrlStep(),
                EnableBatchButtons.Value, EnableQuickTrade.Value, patchedCount));
        }

        internal static int GetShiftStep()
        {
            int val = ShiftStep != null ? ShiftStep.Value : 5;
            return val < 1 ? 1 : val;
        }

        internal static int GetCtrlStep()
        {
            int val = CtrlStep != null ? CtrlStep.Value : 10;
            return val < 1 ? 1 : val;
        }

        internal static bool IsCtrlPressed()
        {
            try
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.ctrlKey != null && kb.ctrlKey.isPressed) return true;
            }
            catch { }

            try
            {
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return true;
            }
            catch { }

            return false;
        }

        internal static bool IsShiftPressed()
        {
            try
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.shiftKey != null && kb.shiftKey.isPressed) return true;
            }
            catch { }

            try
            {
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) return true;
            }
            catch { }

            return false;
        }

        internal static int ResolveStepWithModifiers(int defaultStep)
        {
            if (IsCtrlPressed()) return GetCtrlStep();
            if (IsShiftPressed()) return GetShiftStep();
            return defaultStep;
        }

        internal static int GetQuickTradeStep()
        {
            if (IsCtrlPressed()) return GetCtrlStep();
            if (IsShiftPressed()) return GetShiftStep();
            return 0;
        }

        // Reads native Il2CppSystem.Nullable<int> directly (+0 hasValue, +4 value) to avoid
        // Il2CppInterop's il2cpp_value_box NullReferenceException when HasValue == false.
        private static bool TryGetMaxCountOverride(ItemUseCntPanel panel, out int maxOverride)
        {
            maxOverride = 0;
            if (panel == null) return false;
            try
            {
                if (!_maxCountOffsetResolved)
                {
                    _maxCountOffsetResolved = true;
                    FieldInfo fi = typeof(ItemUseCntPanel).GetField("NativeFieldInfoPtr__maxCount",
                        BindingFlags.Static | BindingFlags.NonPublic);
                    if (fi != null)
                    {
                        IntPtr ptr = (IntPtr)fi.GetValue(null);
                        if (ptr != IntPtr.Zero) _maxCountOffset = (int)IL2CPP.il2cpp_field_get_offset(ptr);
                    }
                }

                if (_maxCountOffset > 0 && panel.Pointer != IntPtr.Zero)
                {
                    IntPtr fieldPtr = IntPtr.Add(panel.Pointer, _maxCountOffset);
                    if (Marshal.ReadByte(fieldPtr) != 0)
                    {
                        maxOverride = Marshal.ReadInt32(fieldPtr, 4);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        internal static int GetMaxCount(ItemUseCntPanel panel)
        {
            if (panel == null) return 1;
            int max = 1;
            int maxOverride;
            if (TryGetMaxCountOverride(panel, out maxOverride))
            {
                max = maxOverride;
            }
            else if (panel._cacheItem != null)
            {
                max = panel._cacheItem.Count;
            }
            return max < 1 ? 1 : max;
        }

        // Common quantity adjustment entry point shared by original +/- and cloned batch buttons.
        internal static void AdjustCount(ItemUseCntPanel panel, int delta)
        {
            if (panel == null || delta == 0) return;
            try
            {
                int maxCount = GetMaxCount(panel);
                int current = panel._count;
                int next = current + delta;
                if (next < 1) next = 1;
                if (next > maxCount) next = maxCount;

                if (next != current)
                {
                    panel._count = next;
                    panel.OnCountChange();
                }
            }
            catch (Exception ex)
            {
                if (LogSource != null) LogSource.LogError("AdjustCount failed: " + ex);
            }
        }

        internal static void SetupItemUseCntPanel(ItemUseCntPanel panel, bool fromOnShow)
        {
            if (panel == null) return;
            try
            {
                int id = panel.GetInstanceID();
                PanelUiState state;
                if (!PanelStates.TryGetValue(id, out state))
                {
                    state = new PanelUiState();
                    PanelStates[id] = state;
                }

                if (EnableWindowModifierKeys.Value && !state.ReboundOriginalButtons)
                {
                    RebindOriginalButtons(panel);
                    state.ReboundOriginalButtons = true;
                }

                if (EnableBatchButtons.Value && fromOnShow)
                {
                    BuildAndCenterRow(panel, state);
                }
            }
            catch (Exception ex)
            {
                if (LogSource != null) LogSource.LogError("SetupItemUseCntPanel failed: " + ex);
            }
        }

        private static void RebindOriginalButtons(ItemUseCntPanel panel)
        {
            if (panel.BtnAddCnt != null)
            {
                Il2CppSystem.Action addAction = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)(delegate
                {
                    AdjustCount(panel, ResolveStepWithModifiers(1));
                }));
                panel.BtnAddCnt.OnClick = addAction;
                panel.BtnAddCnt.OnLongTouchRepeat = addAction;
            }

            if (panel.BtnMinusCnt != null)
            {
                Il2CppSystem.Action minusAction = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)(delegate
                {
                    AdjustCount(panel, -ResolveStepWithModifiers(1));
                }));
                panel.BtnMinusCnt.OnClick = minusAction;
                panel.BtnMinusCnt.OnLongTouchRepeat = minusAction;
            }
        }

        private static void BuildAndCenterRow(ItemUseCntPanel panel, PanelUiState state)
        {
            if (panel.BtnMinusCnt == null || panel.BtnAddCnt == null) return;

            bool isUseMode = panel._cntMode == DefItemUseCntMode.USE;

            // Hide the redundant "數量" label in USE mode.
            UIText title = panel.countTitle != null ? panel.countTitle : panel._countTitle;
            if (title != null && isUseMode) title.gameObject.SetActive(false);

            // Parent directly to the dialog container (panel.content / panel), NOT BtnMinusCnt's
            // parent, because hiding "數量" causes the original row container's UILayout to shift.
            Transform dialogContainer = panel.content != null ? panel.content.transform : panel.transform;
            if (dialogContainer == null) return;

            if (state.ControlRow == null)
            {
                Transform origRowParent = panel.BtnMinusCnt.transform.parent;
                RectTransform minusRt = panel.BtnMinusCnt.GetComponent<RectTransform>();
                state.RowHeight = GetSize(minusRt, false, 36f);
                state.RowY = minusRt != null
                    ? dialogContainer.InverseTransformPoint(minusRt.TransformPoint(minusRt.rect.center)).y
                    : 0f;

                GameObject rowGo = new GameObject(ControlRowName);
                rowGo.layer = dialogContainer.gameObject.layer;

                RectTransform rowRt = rowGo.AddComponent<RectTransform>();
                rowRt.SetParent(dialogContainer, false);
                rowRt.anchorMin = new Vector2(0.5f, 0.5f);
                rowRt.anchorMax = new Vector2(0.5f, 0.5f);
                rowRt.pivot = new Vector2(0.5f, 0.5f);
                rowRt.sizeDelta = new Vector2(800f, state.RowHeight);

                HorizontalLayoutGroup hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.spacing = 10f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                // Prevent any LayoutGroup or Atom UILayout on dialogContainer from moving our row.
                rowGo.AddComponent<LayoutElement>().ignoreLayout = true;
                rowGo.AddComponent<UILayoutElement>().IgnoreLayout = true;

                int shiftStep = GetShiftStep();
                int ctrlStep = GetCtrlStep();
                UIButton btnMinus10 = CloneBatchButton(panel, panel.BtnMinusCnt, rowRt, BtnNameMinus10, "-" + ctrlStep, -ctrlStep);
                UIButton btnMinus5 = CloneBatchButton(panel, panel.BtnMinusCnt, rowRt, BtnNameMinus5, "-" + shiftStep, -shiftStep);
                UIButton btnPlus5 = CloneBatchButton(panel, panel.BtnAddCnt, rowRt, BtnNamePlus5, "+" + shiftStep, shiftStep);
                UIButton btnPlus10 = CloneBatchButton(panel, panel.BtnAddCnt, rowRt, BtnNamePlus10, "+" + ctrlStep, ctrlStep);

                UIText countText = panel.text_1 != null ? panel.text_1 : panel._text_1;
                if (countText != null)
                {
                    countText.alignment = TextAlignmentOptions.Center;
                    countText.enableWordWrapping = false;
                    RectTransform countRt = countText.GetComponent<RectTransform>();
                    if (countRt != null) countRt.sizeDelta = new Vector2(76f, state.RowHeight);
                }

                // Order: [<<] [-10] [-5] [-]  [count]  [+] [+5] [+10] [>>]
                Transform[] items = new Transform[]
                {
                    panel.BtnMinCnt != null ? panel.BtnMinCnt.transform : null,
                    btnMinus10.transform,
                    btnMinus5.transform,
                    panel.BtnMinusCnt.transform,
                    countText != null ? countText.transform : null,
                    panel.BtnAddCnt.transform,
                    btnPlus5.transform,
                    btnPlus10.transform,
                    panel.BtnMaxCnt != null ? panel.BtnMaxCnt.transform : null
                };

                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i] == null) continue;
                    RectTransform rt = items[i].GetComponent<RectTransform>();
                    if (rt == null) continue;
                    float w = GetSize(rt, true, 36f);

                    rt.SetParent(rowRt, false);
                    rt.SetSiblingIndex(i);
                    rt.localScale = Vector3.one;

                    // Explicit LayoutElement width prevents Image.preferredWidth from reporting raw sprite texture size.
                    LayoutElement le = rt.GetComponent<LayoutElement>();
                    if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
                    le.ignoreLayout = false;
                    le.minWidth = w;
                    le.preferredWidth = w;
                    le.flexibleWidth = 0f;
                }

                state.ControlRow = rowRt;

                if (LogSource != null)
                {
                    LogSource.LogInfo(string.Format("BatchTrade row created: dialog='{0}', origParent='{1}', origGrandParent='{2}', rowY={3:F1}",
                        dialogContainer.name,
                        origRowParent != null ? origRowParent.name : "null",
                        (origRowParent != null && origRowParent.parent != null) ? origRowParent.parent.name : "null",
                        state.RowY));
                }
            }

            RectTransform row = state.ControlRow;
            row.gameObject.SetActive(isUseMode);
            if (!isUseMode) return;

            // Center the HorizontalLayoutGroup directly inside dialogContainer (x = 0) and rebuild.
            row.localPosition = new Vector3(0f, state.RowY, 0f);
            row.localScale = Vector3.one;
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);

            RectTransform dialogRt = dialogContainer.GetComponent<RectTransform>();
            if (dialogRt != null)
            {
                float maxW = GetSize(dialogRt, true, 820f) * 0.86f;
                float prefW = LayoutUtility.GetPreferredWidth(row);
                if (prefW > maxW && maxW > 200f)
                {
                    float scale = maxW / prefW;
                    row.localScale = new Vector3(scale, scale, 1f);
                }

                Vector3 dialogCenter = dialogRt.TransformPoint(dialogRt.rect.center);
                row.position = new Vector3(dialogCenter.x, row.position.y, row.position.z);
            }
        }

        private static UIButton CloneBatchButton(
            ItemUseCntPanel panel,
            UIButton sourceBtn,
            Transform parent,
            string objName,
            string label,
            int delta)
        {
            GameObject clone = UnityEngine.Object.Instantiate<GameObject>(sourceBtn.gameObject, parent, false);
            clone.name = objName;

            UIButton btn = clone.GetComponent<UIButton>();
            btn.OnClick = null;
            btn.OnLongTouchRepeat = null;
            btn.OnDoubleClick = null;
            btn.OnLongTouch = null;
            btn.OnBtnDown = null;
            btn.OnBtnUp = null;
            btn.OnRightClick = null;
            btn.OnRightMouseBtnUp = null;
            btn.OnRightMouseBtnDown = null;

            int capturedDelta = delta;
            Il2CppSystem.Action clickAction = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)(delegate
            {
                AdjustCount(panel, capturedDelta);
            }));
            btn.OnClick = clickAction;
            btn.OnLongTouchRepeat = clickAction;

            RectTransform srcRt = sourceBtn.GetComponent<RectTransform>();
            RectTransform dstRt = clone.GetComponent<RectTransform>();
            float h = GetSize(srcRt, false, 36f);
            float w = Math.Max(Math.Max(h * 1.65f, 52f), 22f + label.Length * 11f);
            if (dstRt != null) dstRt.sizeDelta = new Vector2(w, h);

            Image rootImg = clone.GetComponent<Image>();
            if (rootImg != null)
            {
                rootImg.raycastTarget = true;
                if (rootImg.hasBorder) rootImg.type = Image.Type.Sliced;
            }

            // Replace inner icon sprite child with a centered native-styled TMP label.
            for (int i = 0; i < clone.transform.childCount; i++)
            {
                Transform child = clone.transform.GetChild(i);
                if (child != null && (rootImg != null || i > 0))
                {
                    child.gameObject.SetActive(false);
                }
            }

            GameObject labelGo = new GameObject("BatchTrade_Label");
            labelGo.layer = clone.layer;
            RectTransform labelRt = labelGo.AddComponent<RectTransform>();
            labelRt.SetParent(clone.transform, false);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(2f, 0f);
            labelRt.offsetMax = new Vector2(-2f, 0f);

            TextMeshProUGUI tmp = labelGo.AddComponent<TextMeshProUGUI>();
            TMP_Text styleRef = panel.countTitle != null ? (TMP_Text)panel.countTitle : (TMP_Text)panel._text_1;
            if (styleRef != null)
            {
                if (styleRef.font != null) tmp.font = styleRef.font;
                if (styleRef.fontSharedMaterial != null) tmp.fontSharedMaterial = styleRef.fontSharedMaterial;
                tmp.color = styleRef.color;
            }
            float maxFont = Mathf.Clamp(h * 0.56f, 14f, 24f);
            tmp.fontStyle = FontStyles.Normal;
            tmp.fontSize = maxFont;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 11f;
            tmp.fontSizeMax = maxFont;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            tmp.text = label;

            clone.SetActive(true);
            return btn;
        }

        private static float GetSize(RectTransform rt, bool width, float fallback)
        {
            if (rt == null) return fallback;
            float r = width ? rt.rect.width : rt.rect.height;
            if (r > 1f) return r;
            float s = width ? rt.sizeDelta.x : rt.sizeDelta.y;
            return s > 1f ? s : fallback;
        }

        private sealed class PanelUiState
        {
            public bool ReboundOriginalButtons;
            public RectTransform ControlRow;
            public float RowHeight;
            public float RowY;
        }
    }

    [HarmonyPatch(typeof(ItemUseCntPanel), "InitializeCustomCnt")]
    internal static class ItemUseCntInitializeCustomCntPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ItemUseCntPanel __instance)
        {
            Plugin.SetupItemUseCntPanel(__instance, false);
        }
    }

    [HarmonyPatch(typeof(ItemUseCntPanel), "SetData")]
    internal static class ItemUseCntSetDataPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ItemUseCntPanel __instance)
        {
            Plugin.SetupItemUseCntPanel(__instance, true);
        }
    }

    [HarmonyPatch(typeof(NpcDealPanel), "TransformCell")]
    internal static class NpcDealTransformCellQuickTradePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(NpcDealPanel __instance, NpcDealBagGridCell view)
        {
            if (__instance == null || view == null) return true;
            if (!Plugin.EnableQuickTrade.Value) return true;
            if (__instance._isExecutingDeal) return true;

            NpcDealBagGridCellData cellData = view.CellData;
            if (cellData == null || cellData.BagItem == null) return true;

            int available = cellData.BagItem.Count;
            // When 1 item is left, always skip the popup (vanilla handles guards & adds 1 directly).
            if (available <= 1) return true;

            int quickStep = Plugin.GetQuickTradeStep();
            if (quickStep <= 0) return true;

            if (Plugin.QuickTradeStoreBuyOnly.Value &&
                (cellData.ItemSource != DefNpcDealItemSource.Npc || cellData.ItemStatus != DefNpcDealItemStatus.Own))
            {
                return true;
            }

            // Preserve vanilla restrictions & error toasts (equipped artifacts, locked items).
            if (view.DealItem != null && view.DealItem.IsEquippedArtifact) return true;
            if (!NpcDealPanel.TransformCellCheckNpcItemDealUnlock(cellData)) return true;

            // Clamp strictly to existing stock (e.g. 2 left with Shift/Ctrl moves only 2).
            int count = quickStep < available ? quickStep : available;
            if (count <= 0) return true;

            __instance.TransformCellUseCntConfirm(cellData, count);
            __instance.RefreshNpcDropdownAndList();
            __instance.RefreshPlayerDropdownAndList();
            __instance.RefreshDealMoney();
            return false;
        }
    }
}
