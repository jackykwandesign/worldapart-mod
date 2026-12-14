using System;
using System.Collections.Generic;
using Game;
using Game.Model;
using Game.UI.UPFLogic.NpcDaoAlly;
using LubanDatas;
using LubanDatas.data;

namespace NpcTalentSearch
{
    internal sealed class TalentCatalogEntry
    {
        public int Id;
        public string Name;
        public string EffectDesc;
        public string SearchBlob;
        public int Quality;
        public int Category;
        public bool IsPreviewOnly;
        public string QualityColorHex;
        public int HolderCount;
    }

    internal sealed class TownOption
    {
        public string Key;
        public string DisplayName;
        public int DisplayOrder;
        public int NpcCount;
    }

    internal sealed class NpcSearchRecord
    {
        public TbNpcBaseCfgId NpcCfgId;
        public int NpcIdValue;
        public NpcModel Model;
        public string Name;
        public string NameSearchBlob;
        public string TownKey;
        public string TownName;
        public int TownOrder;
        public int RealmId;
        public int LayerId;
        public int Intimacy;
        public int MaxTalentQuality;
        public int HighTierTalentCount;
        public bool IsWorldActive;
        public readonly List<int> TalentIds = new List<int>();
        public readonly HashSet<int> TalentIdSet = new HashSet<int>();
    }

    internal sealed class NpcTalentIndex
    {
        private readonly Dictionary<int, TalentCatalogEntry> _talentById = new Dictionary<int, TalentCatalogEntry>();
        private readonly List<TalentCatalogEntry> _sortedTalents = new List<TalentCatalogEntry>();
        private readonly Dictionary<int, TownMeta> _spaceIdToTown = new Dictionary<int, TownMeta>();
        private readonly List<NpcSearchRecord> _records = new List<NpcSearchRecord>();
        private readonly List<TownOption> _townOptions = new List<TownOption>();

        private IntPtr _indexedWorldPtr = IntPtr.Zero;
        private bool _indexedIncludeUnactivated;
        private bool _indexedIncludePreviewOnly;
        private string _indexedLanguage = string.Empty;

        public IList<TalentCatalogEntry> SortedTalents { get { return _sortedTalents; } }
        public IList<TownOption> TownOptions { get { return _townOptions; } }
        public int TotalIndexedNpcs { get { return _records.Count; } }

        public bool TryGetTalent(int talentId, out TalentCatalogEntry entry)
        {
            return _talentById.TryGetValue(talentId, out entry);
        }

        public void Invalidate()
        {
            _indexedWorldPtr = IntPtr.Zero;
        }

        public void EnsureBuilt(bool includeUnactivated, bool includePreviewOnly, bool forceRebuild)
        {
            GameWorldModel world = GetCurrentWorld();
            if (world == null || world.Pointer == IntPtr.Zero)
            {
                _records.Clear();
                _townOptions.Clear();
                _indexedWorldPtr = IntPtr.Zero;
                return;
            }

            string currentLang = GetCurrentLanguage();
            if (!forceRebuild &&
                _indexedWorldPtr == world.Pointer &&
                _indexedIncludeUnactivated == includeUnactivated &&
                _indexedIncludePreviewOnly == includePreviewOnly &&
                string.Equals(_indexedLanguage, currentLang, StringComparison.Ordinal))
            {
                return;
            }

            Rebuild(world, includeUnactivated, includePreviewOnly, currentLang);
        }

        private void Rebuild(GameWorldModel world, bool includeUnactivated, bool includePreviewOnly, string currentLang)
        {
            _talentById.Clear();
            _sortedTalents.Clear();
            _spaceIdToTown.Clear();
            _records.Clear();
            _townOptions.Clear();

            Tables tables = ConfigManager.T;
            if (tables == null) return;

            BuildTalentCatalog(tables, includePreviewOnly);
            BuildTownLookup(tables);
            ScanWorldNpcs(world, tables, includeUnactivated);
            FinalizeCatalogCountsAndTowns();

            _indexedWorldPtr = world.Pointer;
            _indexedIncludeUnactivated = includeUnactivated;
            _indexedIncludePreviewOnly = includePreviewOnly;
            _indexedLanguage = currentLang;
        }

        private void BuildTalentCatalog(Tables tables, bool includePreviewOnly)
        {
            TbNpcTalent tbTalent = tables.TbNpcTalent;
            if (tbTalent == null || tbTalent.DataList == null) return;

            Il2CppSystem.Collections.Generic.List<NpcTalent> list = tbTalent.DataList;
            int count = list.Count;
            for (int i = 0; i < count; i++)
            {
                NpcTalent row = list[i];
                if (row == null) continue;

                bool previewOnly = Il2CppSafe.IsTalentPreviewOnly(row);
                if (previewOnly && !includePreviewOnly) continue;

                int id = row.id.Value;
                int quality = (int)row.quality;
                string name = Il2CppSafe.GetL10nValue(row.name);
                if (string.IsNullOrEmpty(name)) name = "Talent#" + id;
                string desc = Il2CppSafe.GetL10nValue(row.effect_desc);

                TalentCatalogEntry entry = new TalentCatalogEntry();
                entry.Id = id;
                entry.Name = name;
                entry.EffectDesc = desc;
                entry.SearchBlob = Il2CppSafe.BuildSearchBlob(row.name) + " " + Il2CppSafe.BuildSearchBlob(row.effect_desc);
                entry.Quality = quality;
                entry.Category = row.category;
                entry.IsPreviewOnly = previewOnly;
                entry.QualityColorHex = ResolveQualityHex(quality);
                entry.HolderCount = 0;

                _talentById[id] = entry;
                _sortedTalents.Add(entry);
            }

            // Sort talent tags by Quality descending (Red -> Gold -> Purple -> Blue -> Green),
            // then Category ascending, then Id ascending.
            _sortedTalents.Sort(delegate(TalentCatalogEntry a, TalentCatalogEntry b)
            {
                int cmp = b.Quality.CompareTo(a.Quality);
                if (cmp != 0) return cmp;
                cmp = a.Category.CompareTo(b.Category);
                if (cmp != 0) return cmp;
                return a.Id.CompareTo(b.Id);
            });
        }

        private void BuildTownLookup(Tables tables)
        {
            TbTown tbTown = tables.TbTown;
            if (tbTown == null || tbTown.DataList == null) return;

            Il2CppSystem.Collections.Generic.List<Town> list = tbTown.DataList;
            int count = list.Count;
            for (int i = 0; i < count; i++)
            {
                Town town = list[i];
                if (town == null) continue;

                string name = Il2CppSafe.GetL10nValue(town.townName);
                if (string.IsNullOrEmpty(name)) continue;

                TownMeta meta = new TownMeta();
                meta.Key = "town:" + town.id.Value;
                meta.Name = name;
                meta.Order = town.displayOrder;

                Il2CppSystem.Collections.Generic.List<TbSpaceId> scenes = town.sceneIdGroup;
                if (scenes != null)
                {
                    int sc = scenes.Count;
                    for (int j = 0; j < sc; j++)
                    {
                        int sid = scenes[j].Value;
                        if (!_spaceIdToTown.ContainsKey(sid))
                        {
                            _spaceIdToTown[sid] = meta;
                        }
                    }
                }
            }
        }

        private void ScanWorldNpcs(GameWorldModel world, Tables tables, bool includeUnactivated)
        {
            Il2CppSystem.Collections.Generic.IEnumerable<NpcModel> enumerable = world.IterNpcModels(includeUnactivated);
            if (enumerable == null) return;

            Il2CppSystem.Collections.Generic.IEnumerator<NpcModel> enumerator = enumerable.GetEnumerator();
            if (enumerator == null) return;

            Il2CppSystem.Collections.IEnumerator baseEnum = enumerator.Cast<Il2CppSystem.Collections.IEnumerator>();
            Il2CppSystem.IDisposable disp = enumerator.TryCast<Il2CppSystem.IDisposable>();

            try
            {
                while (baseEnum.MoveNext())
                {
                    NpcModel npc = enumerator.Current;
                    if (npc == null) continue;

                    if (npc.WorldStatus == WorldEntityStatus.Retired) continue;
                    if (!includeUnactivated && !npc.IsWorldActive) continue;

                    NpcBaseCfg cfg = npc.NpcBaseConfig;
                    if (cfg == null) continue;
                    if (cfg.isPet) continue;
                    if (!cfg.can_open_detail_panel) continue;

                    TbNpcBaseCfgId cfgId = npc.NpcCfgId;
                    if (world.IsStaticNpcKilled(cfgId)) continue;

                    NpcSearchRecord rec = new NpcSearchRecord();
                    rec.NpcCfgId = cfgId;
                    rec.NpcIdValue = cfgId.Value;
                    rec.Model = npc;

                    string displayName = npc.NpcName;
                    if (string.IsNullOrEmpty(displayName))
                        displayName = Il2CppSafe.GetL10nValue(cfg.npcName);
                    if (string.IsNullOrEmpty(displayName))
                        displayName = "NPC#" + rec.NpcIdValue;

                    rec.Name = displayName;
                    rec.NameSearchBlob = (displayName + " " + Il2CppSafe.BuildSearchBlob(cfg.npcName)).ToLowerInvariant();
                    rec.IsWorldActive = npc.IsWorldActive;
                    rec.Intimacy = npc.Intimacy;

                    TbCultivateRealmId realmId;
                    if (WorldNpcSearchUtils.TryGetNpcRealmId(npc, out realmId))
                        rec.RealmId = realmId.Value;
                    else
                        rec.RealmId = 0;

                    TbCultivateLayerId layerId;
                    if (WorldNpcSearchUtils.TryGetNpcLayerId(npc, cfg, out layerId))
                        rec.LayerId = layerId.Value;
                    else
                        rec.LayerId = 0;

                    ResolveNpcTown(npc, tables, out rec.TownKey, out rec.TownName, out rec.TownOrder);

                    NpcTalentState talentState = npc.Talent;
                    if (talentState != null && talentState.Slots != null)
                    {
                        Il2CppSystem.Collections.Generic.List<NpcTalentSlotState> slots = talentState.Slots;
                        int slotCount = slots.Count;
                        for (int s = 0; s < slotCount; s++)
                        {
                            NpcTalentSlotState slot = slots[s];
                            if (slot == null) continue;
                            int tid = slot.TalentId.Value;
                            if (tid <= 0) continue;

                            TalentCatalogEntry meta;
                            if (!_talentById.TryGetValue(tid, out meta)) continue;

                            if (rec.TalentIdSet.Add(tid))
                            {
                                rec.TalentIds.Add(tid);
                                meta.HolderCount++;
                                if (meta.Quality > rec.MaxTalentQuality)
                                    rec.MaxTalentQuality = meta.Quality;
                                if (meta.Quality >= 4)
                                    rec.HighTierTalentCount++;
                            }
                        }
                    }

                    _records.Add(rec);
                }
            }
            finally
            {
                if (disp != null) disp.Dispose();
            }
        }

        private void ResolveNpcTown(NpcModel npc, Tables tables, out string townKey, out string townName, out int townOrder)
        {
            townKey = "unknown";
            townName = "未知地點";
            townOrder = 99999;

            SpaceModel spaceModel = npc.CurrentSpace;
            if (spaceModel == null) return;

            int curSpaceId = spaceModel.SpaceId.Value;
            TownMeta directMeta;
            if (_spaceIdToTown.TryGetValue(curSpaceId, out directMeta))
            {
                townKey = directMeta.Key;
                townName = directMeta.Name;
                townOrder = directMeta.Order;
                return;
            }

            // Walk Space.fatherSpace_Ref to locate parent town or MAIN space (e.g. Sect headquarters).
            TbSpace tbSpace = tables.TbSpace;
            if (tbSpace != null)
            {
                Space cur = tbSpace.GetOrDefault(spaceModel.SpaceId);
                Space mainSpace = null;
                Space rootSpace = cur;
                int guard = 0;
                while (cur != null && guard < 12)
                {
                    guard++;
                    int sid = cur.id.Value;
                    TownMeta ancestorMeta;
                    if (_spaceIdToTown.TryGetValue(sid, out ancestorMeta))
                    {
                        townKey = ancestorMeta.Key;
                        townName = ancestorMeta.Name;
                        townOrder = ancestorMeta.Order;
                        return;
                    }

                    if (cur.spaceType == SpaceType.MAIN && mainSpace == null)
                    {
                        mainSpace = cur;
                    }
                    rootSpace = cur;
                    cur = cur.fatherSpace_Ref;
                }

                Space chosen = mainSpace != null ? mainSpace : rootSpace;
                if (chosen != null)
                {
                    string sName = Il2CppSafe.GetL10nValue(chosen.spaceName);
                    if (!string.IsNullOrEmpty(sName))
                    {
                        townKey = "space:" + chosen.id.Value;
                        townName = sName;
                        townOrder = 10000 + chosen.id.Value;
                        return;
                    }
                }
            }

            try
            {
                string visitLoc = NpcDaoAllyPresentation.ResolveVisitLocation(spaceModel);
                if (!string.IsNullOrEmpty(visitLoc))
                {
                    townKey = "loc:" + visitLoc;
                    townName = visitLoc;
                    townOrder = 50000;
                }
            }
            catch { }
        }

        private void FinalizeCatalogCountsAndTowns()
        {
            Dictionary<string, TownOption> map = new Dictionary<string, TownOption>(StringComparer.Ordinal);
            for (int i = 0; i < _records.Count; i++)
            {
                NpcSearchRecord rec = _records[i];
                TownOption opt;
                if (!map.TryGetValue(rec.TownKey, out opt))
                {
                    opt = new TownOption();
                    opt.Key = rec.TownKey;
                    opt.DisplayName = rec.TownName;
                    opt.DisplayOrder = rec.TownOrder;
                    opt.NpcCount = 0;
                    map[rec.TownKey] = opt;
                }
                opt.NpcCount++;
            }

            foreach (KeyValuePair<string, TownOption> kv in map)
            {
                _townOptions.Add(kv.Value);
            }

            _townOptions.Sort(delegate(TownOption a, TownOption b)
            {
                int cmp = a.DisplayOrder.CompareTo(b.DisplayOrder);
                if (cmp != 0) return cmp;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
            });
        }

        public List<NpcSearchRecord> Query(SearchQuery query)
        {
            List<NpcSearchRecord> results = new List<NpcSearchRecord>();
            if (query == null) return results;

            string townKey = query.SelectedTownKey;
            bool hasTown = !string.IsNullOrEmpty(townKey);
            bool hasTalents = query.SelectedTalentIds.Count > 0;
            bool matchAll = query.MatchAllTalents && query.SelectedTalentIds.Count > 1;
            string nameFilter = query.NpcNameQuery != null ? query.NpcNameQuery.Trim().ToLowerInvariant() : string.Empty;
            bool hasName = !string.IsNullOrEmpty(nameFilter);

            for (int i = 0; i < _records.Count; i++)
            {
                NpcSearchRecord rec = _records[i];

                if (hasTown && !string.Equals(rec.TownKey, townKey, StringComparison.Ordinal))
                    continue;

                if (hasName && rec.NameSearchBlob.IndexOf(nameFilter, StringComparison.Ordinal) < 0)
                    continue;

                if (hasTalents)
                {
                    if (matchAll)
                    {
                        bool allMatched = true;
                        foreach (int tid in query.SelectedTalentIds)
                        {
                            if (!rec.TalentIdSet.Contains(tid))
                            {
                                allMatched = false;
                                break;
                            }
                        }
                        if (!allMatched) continue;
                    }
                    else
                    {
                        bool anyMatched = false;
                        foreach (int tid in query.SelectedTalentIds)
                        {
                            if (rec.TalentIdSet.Contains(tid))
                            {
                                anyMatched = true;
                                break;
                            }
                        }
                        if (!anyMatched) continue;
                    }
                }

                results.Add(rec);
            }

            NpcSortMode sortMode = query.SortMode;
            results.Sort(delegate(NpcSearchRecord a, NpcSearchRecord b)
            {
                int cmp;
                if (sortMode == NpcSortMode.TalentQualityDesc)
                {
                    cmp = b.MaxTalentQuality.CompareTo(a.MaxTalentQuality);
                    if (cmp != 0) return cmp;
                    cmp = b.HighTierTalentCount.CompareTo(a.HighTierTalentCount);
                    if (cmp != 0) return cmp;
                    cmp = CompareRealmDesc(a, b);
                    if (cmp != 0) return cmp;
                    cmp = b.Intimacy.CompareTo(a.Intimacy);
                    if (cmp != 0) return cmp;
                }
                else if (sortMode == NpcSortMode.IntimacyDesc)
                {
                    cmp = b.Intimacy.CompareTo(a.Intimacy);
                    if (cmp != 0) return cmp;
                    cmp = CompareRealmDesc(a, b);
                    if (cmp != 0) return cmp;
                    cmp = b.MaxTalentQuality.CompareTo(a.MaxTalentQuality);
                    if (cmp != 0) return cmp;
                }
                else
                {
                    // Default: 修為境界（高→低）
                    cmp = CompareRealmDesc(a, b);
                    if (cmp != 0) return cmp;
                    cmp = b.MaxTalentQuality.CompareTo(a.MaxTalentQuality);
                    if (cmp != 0) return cmp;
                    cmp = b.HighTierTalentCount.CompareTo(a.HighTierTalentCount);
                    if (cmp != 0) return cmp;
                    cmp = b.Intimacy.CompareTo(a.Intimacy);
                    if (cmp != 0) return cmp;
                }
                return a.NpcIdValue.CompareTo(b.NpcIdValue);
            });

            return results;
        }

        private static int CompareRealmDesc(NpcSearchRecord a, NpcSearchRecord b)
        {
            int cmp = b.RealmId.CompareTo(a.RealmId);
            if (cmp != 0) return cmp;
            return b.LayerId.CompareTo(a.LayerId);
        }

        private static string ResolveQualityHex(int quality)
        {
            try
            {
                string hex = NpcTalentCardViewModel.ToQualityColorHex(quality);
                if (!string.IsNullOrEmpty(hex)) return hex;
            }
            catch { }

            switch (quality)
            {
                case 5: return "#E3534D"; // Red
                case 4: return "#E6B44C"; // Gold
                case 3: return "#B673E8"; // Purple
                case 2: return "#5AA9E6"; // Blue
                case 1: return "#6AC47E"; // Green
                default: return "#D0D0D0";
            }
        }

        internal static GameWorldModel GetCurrentWorld()
        {
            try
            {
                return GameStoreManager.CurrentGameWorld;
            }
            catch
            {
                return null;
            }
        }

        private static string GetCurrentLanguage()
        {
            try
            {
                LocalizationManager lm = LocalizationManager.Instance;
                if (lm != null && !string.IsNullOrEmpty(lm.CurrentLanguage))
                    return lm.CurrentLanguage;
            }
            catch { }
            return string.Empty;
        }

        private sealed class TownMeta
        {
            public string Key;
            public string Name;
            public int Order;
        }
    }
}
