using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Game;
using HarmonyLib;
using LubanDatas;
using LubanDatas.data;

namespace MonthlyRestock9999
{
    [BepInPlugin(Guid, PluginName, PluginVersion)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.local.buwenfanchen.monthlyrestock9999";
        public const string PluginName = "Monthly Shop Restock 9999";
        public const string PluginVersion = "1.0.1";

        internal static ManualLogSource LogSource;
        internal static ConfigEntry<int> TargetCount;
        internal static ConfigEntry<int> MinOriginalCount;
        internal static ConfigEntry<bool> IncludeSpiritStones;

        public override void Load()
        {
            LogSource = Log;
            TargetCount = Config.Bind("General", "TargetCount", 9999,
                "Target monthly restock quantity for NPC shops (EVERY_MONTH items).");
            MinOriginalCount = Config.Bind("General", "MinOriginalCount", 1,
                "Only raise items whose original restock count is >= this value (e.g. set to 5 to leave 1-per-month uniques unchanged).");
            IncludeSpiritStones = Config.Bind("General", "IncludeSpiritStones", false,
                "Whether to also touch Spirit Stones (itemId 50000, which already restock 100000/200000).");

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

            TryPatchAlreadyLoadedTables();
            Log.LogInfo(string.Format("{0} v{1} loaded (TargetCount={2}, MinOriginalCount={3}, Hooks={4}).",
                PluginName, PluginVersion, TargetCount.Value, MinOriginalCount.Value, patchedCount));
        }

        private static void TryPatchAlreadyLoadedTables()
        {
            try
            {
                Tables tables = ConfigManager.T;
                if (tables != null)
                {
                    int updated = ApplyToTables(tables);
                    if (updated > 0)
                    {
                        LogSource.LogInfo(string.Format("Patched {0} already-loaded monthly supply entries.", updated));
                    }
                }
            }
            catch
            {
                // ConfigManager may not be initialized yet during early Chainloader startup.
            }
        }

        internal static bool ShouldBoost(NpcSupplyItem item, int currentCount)
        {
            if (item == null) return false;
            if (item.supplyType != NpcHoldItemSupplyType.EVERY_MONTH) return false;
            if (!IncludeSpiritStones.Value && item.itemId.Value == 50000) return false;
            return currentCount >= MinOriginalCount.Value && currentCount < TargetCount.Value;
        }

        internal static bool ApplyToSupplyItem(NpcSupplyItem item)
        {
            if (item == null) return false;
            int rawCount = item._count_k__BackingField;
            if (!ShouldBoost(item, rawCount)) return false;
            item._count_k__BackingField = TargetCount.Value;
            return true;
        }

        internal static int ApplyToRule(NpcBagRule rule)
        {
            if (rule == null) return 0;
            var list = rule.supplyItemList;
            if (list == null) return 0;

            int updated = 0;
            int count = list.Count;
            for (int i = 0; i < count; i++)
            {
                if (ApplyToSupplyItem(list[i]))
                {
                    updated++;
                }
            }
            return updated;
        }

        internal static int ApplyToTables(Tables tables)
        {
            if (tables == null || tables.TbNpcBagRule == null) return 0;
            var rules = tables.TbNpcBagRule.DataList;
            if (rules == null) return 0;

            int updated = 0;
            int ruleCount = rules.Count;
            for (int i = 0; i < ruleCount; i++)
            {
                updated += ApplyToRule(rules[i]);
            }
            return updated;
        }
    }

    [HarmonyPatch(typeof(ConfigManager), "PublishTables")]
    internal static class PublishTablesPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Tables tables)
        {
            int updated = Plugin.ApplyToTables(tables);
            if (updated > 0 && Plugin.LogSource != null)
            {
                Plugin.LogSource.LogInfo(string.Format("PublishTables: updated {0} monthly supply entries to {1}.",
                    updated, Plugin.TargetCount.Value));
            }
        }
    }

    [HarmonyPatch(typeof(ConfigManager), "LoadTables")]
    internal static class LoadTablesPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Tables __result)
        {
            int updated = Plugin.ApplyToTables(__result);
            if (updated > 0 && Plugin.LogSource != null)
            {
                Plugin.LogSource.LogInfo(string.Format("LoadTables: updated {0} monthly supply entries to {1}.",
                    updated, Plugin.TargetCount.Value));
            }
        }
    }

    [HarmonyPatch(typeof(NpcBagRule), "GetPreparedSupply")]
    internal static class GetPreparedSupplyPatch
    {
        [HarmonyPrefix]
        private static void Prefix(NpcBagRule __instance)
        {
            int updated = Plugin.ApplyToRule(__instance);
            if (updated > 0 && Plugin.LogSource != null)
            {
                Plugin.LogSource.LogInfo(string.Format("GetPreparedSupply: updated {0} entries for npcId={1}.",
                    updated, __instance.npcId.Value));
            }
        }
    }

    // NOTE: Do NOT hook NpcSupplyItem.get_count. In IL2CPP builds with MSVC /OPT:ICF,
    // trivial field getters (`mov eax, [rcx+0x14]; ret`) are folded together across hundreds
    // of unrelated types (including Enumerable.Range's iterator Current getter), so detouring
    // get_count corrupts unrelated callers (e.g. UPFAlchemyPreparePanel.RefreshProtoInfo).
    // Mutating _count_k__BackingField in the table/supply lifecycle hooks below is sufficient.

    [HarmonyPatch(typeof(NpcLogicManager), "CheckAndSupplyAll")]
    internal static class CheckAndSupplyAllPatch
    {
        [HarmonyPrefix]
        private static void Prefix(NpcHoldItemSupplyType supplyType)
        {
            if (supplyType == NpcHoldItemSupplyType.EVERY_MONTH && Plugin.LogSource != null)
            {
                int updated = Plugin.ApplyToTables(ConfigManager.T);
                Plugin.LogSource.LogInfo(string.Format("CheckAndSupplyAll(EVERY_MONTH) triggered (newly updated={0}).", updated));
            }
        }
    }
}
