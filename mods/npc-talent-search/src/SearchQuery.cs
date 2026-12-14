using System.Collections.Generic;

namespace NpcTalentSearch
{
    internal enum NpcSortMode
    {
        RealmDesc = 0,
        TalentQualityDesc = 1,
        IntimacyDesc = 2
    }

    internal sealed class SearchQuery
    {
        public string SelectedTownKey;
        public readonly HashSet<int> SelectedTalentIds = new HashSet<int>();
        public bool MatchAllTalents;
        public bool IncludeUnactivated;
        public string NpcNameQuery;
        public NpcSortMode SortMode;
        public int PageIndex;

        public SearchQuery(bool defaultIncludeUnactivated)
        {
            SelectedTownKey = string.Empty;
            MatchAllTalents = false;
            IncludeUnactivated = defaultIncludeUnactivated;
            NpcNameQuery = string.Empty;
            SortMode = NpcSortMode.RealmDesc;
            PageIndex = 0;
        }

        public bool HasActiveFilter()
        {
            if (!string.IsNullOrEmpty(SelectedTownKey)) return true;
            if (SelectedTalentIds.Count > 0) return true;
            if (!string.IsNullOrEmpty(NpcNameQuery) && NpcNameQuery.Trim().Length > 0) return true;
            return false;
        }

        public void Reset(bool defaultIncludeUnactivated)
        {
            SelectedTownKey = string.Empty;
            SelectedTalentIds.Clear();
            MatchAllTalents = false;
            IncludeUnactivated = defaultIncludeUnactivated;
            NpcNameQuery = string.Empty;
            SortMode = NpcSortMode.RealmDesc;
            PageIndex = 0;
        }
    }
}
