using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using LubanDatas;
using LubanDatas.data;

namespace NpcTalentSearch
{
    internal static class Il2CppSafe
    {
        private static bool _previewOnlyResolved;
        private static int _previewOnlyOffset = -1;

        private static bool _singleTabResolved;
        private static int _singleTabOffset = -1;

        // Reads Il2CppSystem.Nullable<bool> directly from native memory (+0 hasValue, +1 value)
        // to avoid Il2CppInterop NullReferenceException when HasValue == false.
        internal static bool IsTalentPreviewOnly(NpcTalent talent)
        {
            if (talent == null || talent.Pointer == IntPtr.Zero) return false;
            try
            {
                if (!_previewOnlyResolved)
                {
                    _previewOnlyResolved = true;
                    FieldInfo fi = typeof(NpcTalent).GetField(
                        "NativeFieldInfoPtr__preview_only_k__BackingField",
                        BindingFlags.Static | BindingFlags.NonPublic);
                    if (fi != null)
                    {
                        IntPtr ptr = (IntPtr)fi.GetValue(null);
                        if (ptr != IntPtr.Zero) _previewOnlyOffset = (int)IL2CPP.il2cpp_field_get_offset(ptr);
                    }
                }

                if (_previewOnlyOffset > 0)
                {
                    IntPtr fieldPtr = IntPtr.Add(talent.Pointer, _previewOnlyOffset);
                    bool hasValue = Marshal.ReadByte(fieldPtr, 0) != 0;
                    if (hasValue)
                    {
                        return Marshal.ReadByte(fieldPtr, 1) != 0;
                    }
                    return false;
                }
            }
            catch { }
            return false;
        }

        // Safely checks whether PausePanel.m_SingleTabPanelId has a value without boxing Nullable<PanelId>.
        internal static bool HasSingleTabPanel(Game.PausePanel panel)
        {
            if (panel == null || panel.Pointer == IntPtr.Zero) return false;
            try
            {
                if (!_singleTabResolved)
                {
                    _singleTabResolved = true;
                    FieldInfo fi = typeof(Game.PausePanel).GetField(
                        "NativeFieldInfoPtr_m_SingleTabPanelId",
                        BindingFlags.Static | BindingFlags.NonPublic);
                    if (fi != null)
                    {
                        IntPtr ptr = (IntPtr)fi.GetValue(null);
                        if (ptr != IntPtr.Zero) _singleTabOffset = (int)IL2CPP.il2cpp_field_get_offset(ptr);
                    }
                }

                if (_singleTabOffset > 0)
                {
                    IntPtr fieldPtr = IntPtr.Add(panel.Pointer, _singleTabOffset);
                    return Marshal.ReadByte(fieldPtr, 0) != 0;
                }
            }
            catch { }
            return false;
        }

        internal static string GetL10nValue(L10nText text)
        {
            if (text == null) return string.Empty;
            try
            {
                string v = text.Value;
                return v != null ? v : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        // Builds a lowercase search blob combining current locale + zh-Hant + zh-Hans + en-US
        // so both Traditional and Simplified Chinese queries match seamlessly.
        internal static string BuildSearchBlob(L10nText text)
        {
            if (text == null) return string.Empty;
            string primary = GetL10nValue(text);
            string hant = TryGetLang(text, "zh-Hant");
            string hans = TryGetLang(text, "zh-Hans");
            string en = TryGetLang(text, "en-US");

            string combined = primary;
            if (!string.IsNullOrEmpty(hant) && combined.IndexOf(hant, StringComparison.OrdinalIgnoreCase) < 0)
                combined = combined + " " + hant;
            if (!string.IsNullOrEmpty(hans) && combined.IndexOf(hans, StringComparison.OrdinalIgnoreCase) < 0)
                combined = combined + " " + hans;
            if (!string.IsNullOrEmpty(en) && combined.IndexOf(en, StringComparison.OrdinalIgnoreCase) < 0)
                combined = combined + " " + en;

            return combined.ToLowerInvariant();
        }

        private static string TryGetLang(L10nText text, string langCode)
        {
            try
            {
                string s = text.GetText(langCode);
                return s != null ? s : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
