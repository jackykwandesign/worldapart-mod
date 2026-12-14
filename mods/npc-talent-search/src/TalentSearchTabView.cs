using System;
using System.Collections.Generic;
using A1.UPF.Runtime.Binding;
using A1.UPF.Runtime.Events;
using A1.UPF.Runtime.Items;
using A1.UPF.Runtime.Overlay;
using A1.UPF.Runtime.Popover;
using A1.UPF.Runtime.Preview;
using Game;
using Game.Model;
using Game.UI.UPFLogic.Common.CommonConfirm;
using Game.UI.UPFLogic.NpcDaoAlly;
using Game.UI.UPFLogic.SpaceMap;
using Il2CppInterop.Runtime;
using LubanDatas;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NpcTalentSearch
{
    internal sealed class TalentSearchTabView
    {
        private const string DaoAllyPrefabPath = "Assets/Res/GUI/Prefabs/UPF/NpcDaoAlly/NpcDaoAllyPanel.prefab";
        private const int GridColumns = 5;
        private const float DefaultNavbarHeight = 92f;
        private const float HorizontalMargin = 80f;
        private const float PaginationBarHeight = 42f;
        private const float CardSpacingX = 25f;
        private const float CardSpacingY = 25f;
        private const float DefaultNativeCardHeight = 398f;
        private const float NameSearchDebounceSec = 0.16f;

        private readonly PausePanel _pausePanel;
        private readonly NpcTalentIndex _index = new NpcTalentIndex();
        private readonly SearchQuery _query;
        private readonly List<CardSlot> _cardPool = new List<CardSlot>();

        // Read-only asset handle to extract native AllyCard template & parchment background sprite.
        private AssetHandleWrap _prefabHandle;
        private GameObject _allyCardTemplate;
        private Sprite _backgroundSprite;
        private float _nativeCardHeight = DefaultNativeCardHeight;
        private bool _assetsLoading;
        private bool _assetsReady;
        private bool _isVisible;
        private bool _coveredByDetailPanel;

        // Clean standalone tab hierarchy:
        // Root -> [Background, MainColumn (NavbarSpacer + FilterBar + CardArea + PaginationBar), PopupLayer, __UPFRootPortalHost]
        private GameObject _rootGo;
        private RectTransform _rootRt;
        private RectTransform _portalHostRt;
        private Image _backgroundImg;
        private GameObject _mainColumnGo;
        private LayoutElement _navbarSpacerLe;
        private RectTransform _filterBarRt;
        private GameObject _emptyPromptGo;
        private TextMeshProUGUI _emptyPromptText;
        private ScrollRect _cardScrollRect;
        private RectTransform _cardGridContentRt;
        private GridLayoutGroup _cardGridLayout;
        private UPFViewBase _cardCommandCallerView;
        private NpcDaoAllyViewModel _commandHost;
        private TextMeshProUGUI _loadingText;
        private UiStyle _style;

        // Filter bar controls
        private TextMeshProUGUI _townBtnText;
        private TextMeshProUGUI _talentBtnText;
        private TextMeshProUGUI _sortBtnText;
        private TextMeshProUGUI _countText;
        private Image _unactivatedBox;
        private TMP_InputField _nameInput;
        private GameObject _chipsRowGo;
        private RectTransform _chipsContainerRt;
        private GameObject _matchAllCheckboxGo;
        private Image _matchAllBox;

        // Pagination controls
        private GameObject _paginationBarGo;
        private Button _prevPageBtn;
        private Button _nextPageBtn;
        private TextMeshProUGUI _pageInfoText;

        // Popups (Town / Talent Picker / Sort)
        private GameObject _popupBackdropGo;
        private GameObject _townPopupGo;
        private RectTransform _townPopupRt;
        private RectTransform _townListContent;
        private GameObject _talentPopupGo;
        private RectTransform _talentPopupRt;
        private TMP_InputField _talentSearchInput;
        private RectTransform _talentListContent;
        private int _talentPopupQualityFilter;  // 0 = All, 1..5
        private int _talentPopupCategoryFilter; // 0 = All, 1..6
        private bool _talentPopupHideZero = true;
        private Image _talentHideZeroBox;
        private readonly Dictionary<int, Image> _qualityTabImages = new Dictionary<int, Image>();
        private readonly Dictionary<int, Image> _categoryTabImages = new Dictionary<int, Image>();
        private GameObject _sortPopupGo;
        private RectTransform _sortPopupRt;

        // Live query state
        private List<NpcSearchRecord> _lastResults = new List<NpcSearchRecord>();
        private readonly List<TbNpcBaseCfgId> _lastResultIds = new List<TbNpcBaseCfgId>();
        private bool _nameDebouncePending;
        private float _nameDebounceTime;
        private bool _suppressNameCallback;
        private bool _suppressTalentSearchCallback;

        public bool IsVisible { get { return _isVisible; } }
        public IList<TbNpcBaseCfgId> CurrentResultIds { get { return _lastResultIds; } }

        public TalentSearchTabView(PausePanel pausePanel)
        {
            _pausePanel = pausePanel;
            _query = new SearchQuery(Plugin.GetDefaultIncludeUnactivated());
        }

        public bool IsAnyInputFocused()
        {
            if (!_isVisible) return false;
            if (_nameInput != null && _nameInput.isFocused) return true;
            if (_talentSearchInput != null && _talentSearchInput.isFocused) return true;
            return false;
        }

        public bool IsAnyPopupOpen()
        {
            if (!_isVisible) return false;
            if (_townPopupGo != null && _townPopupGo.activeSelf) return true;
            if (_talentPopupGo != null && _talentPopupGo.activeSelf) return true;
            if (_sortPopupGo != null && _sortPopupGo.activeSelf) return true;
            return false;
        }

        public bool HandleEscape()
        {
            if (!_isVisible) return false;
            if (IsAnyPopupOpen())
            {
                CloseAllPopups();
                return true;
            }
            if (_nameInput != null && _nameInput.isFocused)
            {
                _nameInput.DeactivateInputField();
                return true;
            }
            return false;
        }

        public void Show()
        {
            _isVisible = true;
            _coveredByDetailPanel = false;
            EnsureRootCreated();

            if (_rootGo != null)
            {
                _rootGo.SetActive(true);
                _rootGo.transform.SetAsLastSibling();
            }
            if (_mainColumnGo != null)
            {
                _mainColumnGo.SetActive(true);
            }

            if (!_assetsReady)
            {
                BeginLoadNativeAssets();
                return;
            }

            UpdateNavbarSpacerAndCardSize();
            _index.Invalidate();
            RefreshSearchResults(true);
        }

        public void Hide()
        {
            _isVisible = false;
            CloseAllPopups();
            CloseActiveCardPortals();
            if (_nameInput != null && _nameInput.isFocused)
            {
                _nameInput.DeactivateInputField();
            }
            if (_rootGo != null)
            {
                _rootGo.SetActive(false);
            }
        }

        public void Tick()
        {
            if (!_isVisible) return;
            SyncDetailOverlayCoverage(null);

            if (_nameDebouncePending && Time.unscaledTime >= _nameDebounceTime)
            {
                _nameDebouncePending = false;
                _query.PageIndex = 0;
                RefreshSearchResults(false);
            }
        }

        // Single-toggle overlay handling: hides MainColumn while NpcDetailPanel is open,
        // leaving only the solid native parchment Background visible behind NpcDetailPanel.
        public void SyncDetailOverlayCoverage(bool? forceCovered)
        {
            if (!_isVisible || !_assetsReady) return;
            bool covered = false;
            if (forceCovered.HasValue)
            {
                covered = forceCovered.Value;
            }
            else
            {
                try
                {
                    UIManager uiMgr = UIManager.Instance;
                    if (uiMgr != null && uiMgr.IsPanelShowing(PanelId.NpcDetailPanel) != null)
                        covered = true;
                }
                catch { }
            }

            if (covered == _coveredByDetailPanel) return;
            _coveredByDetailPanel = covered;

            if (covered)
            {
                CloseAllPopups();
                CloseActiveCardPortals();
                if (_nameInput != null && _nameInput.isFocused) _nameInput.DeactivateInputField();
            }

            if (_mainColumnGo != null)
            {
                _mainColumnGo.SetActive(!covered);
            }
        }

        public void Dispose()
        {
            Hide();
            _cardPool.Clear();
            if (_prefabHandle != null)
            {
                try { _prefabHandle.UnUse(); } catch { }
                _prefabHandle = null;
            }
            if (_rootGo != null)
            {
                try { UnityEngine.Object.Destroy(_rootGo); } catch { }
                _rootGo = null;
            }
        }

        private void EnsureRootCreated()
        {
            if (_rootGo != null || _pausePanel == null) return;

            Transform parent = _pausePanel.ContentRoot != null ? (Transform)_pausePanel.ContentRoot : _pausePanel.transform;
            int layer = parent.gameObject.layer;

            _style = UiStyle.CaptureFrom(_pausePanel.transform);

            _rootGo = UiFactory.CreateRect("NpcTalentSearch_TabRoot", parent, layer);
            _rootRt = _rootGo.GetComponent<RectTransform>();
            _rootRt.anchorMin = Vector2.zero;
            _rootRt.anchorMax = Vector2.one;
            _rootRt.offsetMin = Vector2.zero;
            _rootRt.offsetMax = Vector2.zero;
            UiFactory.MarkIgnoreAtomLayout(_rootGo);

            // Solid background layer (populated with native parchment sprite once prefab loads).
            GameObject bgGo = UiFactory.CreateRect("Background", _rootGo.transform, layer);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _backgroundImg = UiFactory.AddBackground(bgGo, new Color(0.74f, 0.68f, 0.56f, 1f), true);

            GameObject loadingGo = UiFactory.CreateRect("LoadingOverlay", _rootGo.transform, layer);
            RectTransform lrt = loadingGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            _loadingText = UiFactory.CreateText("LoadingText", loadingGo.transform, _style,
                "載入尋才介面中…", 22f, UiStyle.TextGold, TextAlignmentOptions.Center, false);
        }

        private void BeginLoadNativeAssets()
        {
            if (_assetsLoading || _assetsReady) return;
            _assetsLoading = true;

            try
            {
                GameResourceManager resMgr = GameResourceManager.Instance;
                if (resMgr == null)
                {
                    SetLoadingError("無法取得資源管理器。");
                    _assetsLoading = false;
                    return;
                }

                Il2CppSystem.Action<AssetHandleWrap> onLoaded =
                    DelegateSupport.ConvertDelegate<Il2CppSystem.Action<AssetHandleWrap>>(
                        (Action<AssetHandleWrap>)OnDaoAllyPrefabAssetLoaded);

                resMgr.LoadResAsync<GameObject>(DaoAllyPrefabPath, onLoaded, 0u);
            }
            catch (Exception ex)
            {
                _assetsLoading = false;
                if (Plugin.LogSource != null) Plugin.LogSource.LogError("LoadResAsync failed: " + ex);
                SetLoadingError("載入介面資源失敗，請查看 BepInEx LogOutput.log。");
            }
        }

        private void SetLoadingError(string msg)
        {
            if (_loadingText != null)
            {
                _loadingText.gameObject.SetActive(true);
                _loadingText.text = msg;
            }
        }

        private void OnDaoAllyPrefabAssetLoaded(AssetHandleWrap wrap)
        {
            _assetsLoading = false;
            try
            {
                if (_rootGo == null)
                {
                    if (wrap != null) { try { wrap.UnUse(); } catch { } }
                    return;
                }

                if (wrap == null || wrap.AssetObject == null)
                {
                    SetLoadingError("找不到同道介面預製體資源。");
                    return;
                }

                _prefabHandle = wrap;
                try { _prefabHandle.UseOnce(); } catch { }

                GameObject prefab = wrap.AssetObject.TryCast<GameObject>();
                if (prefab == null)
                {
                    SetLoadingError("預製體轉換失敗。");
                    return;
                }

                // Extract ONLY the native AllyCard template & parchment background sprite without instantiating NpcDaoAllyPanel.
                ExtractAssetsFromPrefab(prefab);
                if (_allyCardTemplate == null)
                {
                    SetLoadingError("找不到原生同道卡片模板 (allyRow_Template1)。");
                    return;
                }

                if (_style == null || _style.Font == null)
                {
                    _style = UiStyle.CaptureFrom(_allyCardTemplate.transform);
                }

                if (_backgroundImg != null && _backgroundSprite != null)
                {
                    _backgroundImg.sprite = _backgroundSprite;
                    _backgroundImg.color = Color.white;
                }

                BuildStandaloneTabLayout();
                UpdateNavbarSpacerAndCardSize();

                if (_loadingText != null) _loadingText.gameObject.SetActive(false);

                _assetsReady = true;
                if (_isVisible)
                {
                    _index.Invalidate();
                    RefreshSearchResults(true);
                }
            }
            catch (Exception ex)
            {
                if (Plugin.LogSource != null) Plugin.LogSource.LogError("OnDaoAllyPrefabAssetLoaded failed: " + ex);
                SetLoadingError("初始化尋才介面時發生錯誤。");
            }
        }

        private void ExtractAssetsFromPrefab(GameObject prefab)
        {
            // 1. Background parchment sprite
            try
            {
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<Image> imgs =
                    prefab.GetComponentsInChildren<Image>(true);
                if (imgs != null)
                {
                    for (int i = 0; i < imgs.Length; i++)
                    {
                        Image img = imgs[i];
                        if (img == null || img.sprite == null) continue;
                        string sName = img.sprite.name;
                        if (!string.IsNullOrEmpty(sName) &&
                            sName.IndexOf("background", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _backgroundSprite = img.sprite;
                            break;
                        }
                    }
                }
            }
            catch { }

            // 2. Single AllyCard template (allyRow_Template1, bound to DaoAllyItem)
            HashSet<int> visited = new HashSet<int>();
            _allyCardTemplate = FindAllyCardTemplateRecursive(prefab, visited, 0);

            if (_allyCardTemplate != null)
            {
                // Exact native card row height from DaoAllyRow.EstimatedMainAxisSize (398px in NpcDaoAllyPanel.upf).
                float h = DefaultNativeCardHeight;
                try
                {
                    Il2CppSystem.Collections.Generic.List<DaoAllyItem> emptyList =
                        new Il2CppSystem.Collections.Generic.List<DaoAllyItem>();
                    DaoAllyRow sampleRow = new DaoAllyRow(emptyList);
                    float est = sampleRow.EstimatedMainAxisSize;
                    if (est >= 300f && est <= 600f) h = est;
                }
                catch { }
                _nativeCardHeight = h;

                if (Plugin.EnableDebugLayoutLog != null && Plugin.EnableDebugLayoutLog.Value && Plugin.LogSource != null)
                {
                    Plugin.LogSource.LogInfo(string.Format(
                        "Extracted AllyCard template '{0}' nativeHeight={1:F1}, bgSprite='{2}'",
                        _allyCardTemplate.name, _nativeCardHeight,
                        _backgroundSprite != null ? _backgroundSprite.name : "null"));
                }
            }
        }

        private static GameObject FindAllyCardTemplateRecursive(GameObject root, HashSet<int> visited, int depth)
        {
            if (root == null || depth > 5) return null;
            int id = root.GetInstanceID();
            if (!visited.Add(id)) return null;

            if (IsAllyCardTemplate(root)) return root;

            // Check UPF ItemsPresenter / VirtualItemsPresenter _templateEntries (where UPF stores row & card templates).
            try
            {
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<ItemsPresenter> presenters =
                    root.GetComponentsInChildren<ItemsPresenter>(true);
                if (presenters != null)
                {
                    for (int i = 0; i < presenters.Length; i++)
                    {
                        ItemsPresenter p = presenters[i];
                        if (p == null || p._templateEntries == null) continue;
                        int cnt = p._templateEntries.Count;
                        for (int j = 0; j < cnt; j++)
                        {
                            TemplateEntry entry = p._templateEntries[j];
                            if (entry == null || entry.prefab == null) continue;
                            GameObject found = FindAllyCardTemplateRecursive(entry.prefab, visited, depth + 1);
                            if (found != null) return found;
                        }
                    }
                }
            }
            catch { }

            // Check UPFViewBase.Def.templatePresenters variants as a second path.
            try
            {
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<UPFViewBase> views =
                    root.GetComponentsInChildren<UPFViewBase>(true);
                if (views != null)
                {
                    for (int i = 0; i < views.Length; i++)
                    {
                        UPFViewBase v = views[i];
                        if (v == null) continue;
                        if (IsAllyCardTemplate(v.gameObject)) return v.gameObject;
                        UPFViewDef def = v.Def;
                        if (def == null || def.templatePresenters == null) continue;
                        for (int tp = 0; tp < def.templatePresenters.Length; tp++)
                        {
                            UPFTemplatePresenter pres = def.templatePresenters[tp];
                            if (pres == null || pres.variants == null) continue;
                            for (int vi = 0; vi < pres.variants.Length; vi++)
                            {
                                UPFTemplateVariant variant = pres.variants[vi];
                                if (variant == null || variant.prefab == null) continue;
                                GameObject found = FindAllyCardTemplateRecursive(variant.prefab, visited, depth + 1);
                                if (found != null) return found;
                            }
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        private static bool IsAllyCardTemplate(GameObject go)
        {
            if (go == null) return false;
            if (string.Equals(go.name, "allyRow_Template1", StringComparison.OrdinalIgnoreCase))
                return true;

            try
            {
                UPFViewBase v = go.GetComponent<UPFViewBase>();
                if (v != null && v.Def != null && !string.IsNullOrEmpty(v.Def.dataContextTypeName) &&
                    v.Def.dataContextTypeName.IndexOf("DaoAllyItem", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            catch { }

            return false;
        }

        private void BuildStandaloneTabLayout()
        {
            int layer = _rootGo.layer;

            // --- MainColumn: TopNavbarSpacer + FilterBar + CardArea + PaginationBar ---
            _mainColumnGo = UiFactory.CreateRect("MainColumn", _rootGo.transform, layer);
            RectTransform mcRt = _mainColumnGo.GetComponent<RectTransform>();
            mcRt.anchorMin = Vector2.zero;
            mcRt.anchorMax = Vector2.one;
            mcRt.offsetMin = new Vector2(HorizontalMargin, 10f);
            mcRt.offsetMax = new Vector2(-HorizontalMargin, 0f);
            UiFactory.MarkIgnoreAtomLayout(_mainColumnGo);

            VerticalLayoutGroup mainVlg = _mainColumnGo.AddComponent<VerticalLayoutGroup>();
            mainVlg.childAlignment = TextAnchor.UpperCenter;
            mainVlg.spacing = 10f;
            mainVlg.padding = new RectOffset(0, 0, 0, 0);
            mainVlg.childControlWidth = true;
            mainVlg.childControlHeight = true;
            mainVlg.childForceExpandWidth = true;
            mainVlg.childForceExpandHeight = false;

            // 1. TopNavbarSpacer placeholder (prevents PausePanel's top navbar from covering content)
            GameObject spacerGo = UiFactory.CreateRect("TopNavbarSpacer", _mainColumnGo.transform, layer);
            _navbarSpacerLe = UiFactory.SetLayoutSize(spacerGo, -1f, -1f, DefaultNavbarHeight, DefaultNavbarHeight, 1f);
            _navbarSpacerLe.flexibleHeight = 0f;

            // 2. Search Filter Bar (auto-sizes cleanly for 1 or 2 rows inside VerticalLayoutGroup)
            BuildFilterBar(_mainColumnGo.transform, layer);

            // 3. Card Area (flexibleHeight = 1 fills exact remaining space between FilterBar & PaginationBar)
            GameObject cardAreaGo = UiFactory.CreateRect("CardArea", _mainColumnGo.transform, layer);
            LayoutElement cardAreaLe = UiFactory.SetLayoutSize(cardAreaGo, -1f, -1f, 200f, -1f, 1f);
            cardAreaLe.flexibleHeight = 1f;

            _cardScrollRect = UiFactory.CreateGridScrollView(
                "CardScrollView",
                cardAreaGo.transform,
                GridColumns,
                new Vector2(320f, _nativeCardHeight),
                new Vector2(CardSpacingX, CardSpacingY),
                out _cardGridContentRt,
                out _cardGridLayout);

            // Lightweight UPF caller host for AllyCard's DetailsFor / VisitFor / RemoveFor bindings.
            _commandHost = new NpcDaoAllyViewModel();
            _commandHost.add_DetailRequested(DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)OnCardDetailRequested));
            _commandHost.add_VisitRequested(DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)OnCardVisitRequested));
            _commandHost.add_RemoveRequested(DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)OnCardRemoveRequested));
            _commandHost.add_CloseRequested(DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)OnPanelCloseRequested));

            _cardCommandCallerView = _cardGridContentRt.gameObject.AddComponent<UPFViewBase>();
            _cardCommandCallerView.Configure(new UPFViewCall(), new UPFViewDef());
            _cardCommandCallerView.SetDataContext(_commandHost);

            // Centered prompt inside CardArea when no filter is active or 0 matches
            _emptyPromptGo = UiFactory.CreateRect("EmptyPrompt", cardAreaGo.transform, layer);
            RectTransform eprt = _emptyPromptGo.GetComponent<RectTransform>();
            eprt.anchorMin = Vector2.zero;
            eprt.anchorMax = Vector2.one;
            eprt.offsetMin = Vector2.zero;
            eprt.offsetMax = Vector2.zero;
            _emptyPromptText = UiFactory.CreateText("EmptyPromptText", _emptyPromptGo.transform, _style,
                "請選擇城鎮、天賦或輸入修士名稱以開始搜尋", 22f, new Color(0.24f, 0.21f, 0.16f, 0.90f),
                TextAlignmentOptions.Center, true);
            _emptyPromptGo.SetActive(false);

            // 4. Pagination Bar (auto-hidden when <= 1 page)
            BuildPaginationBar(_mainColumnGo.transform, layer);

            // 5. Floating Popup Layer (anchored on _rootGo so dropdowns render cleanly above everything)
            BuildPopupBackdropAndPopups(layer);

            // 6. Native UPF Portal Host for AllyCard talent hover popovers (NpcTalentTooltip)
            GameObject portalHostGo = UiFactory.CreateRect("__UPFRootPortalHost", _rootGo.transform, layer);
            _portalHostRt = portalHostGo.GetComponent<RectTransform>();
            _portalHostRt.anchorMin = Vector2.zero;
            _portalHostRt.anchorMax = Vector2.one;
            _portalHostRt.offsetMin = Vector2.zero;
            _portalHostRt.offsetMax = Vector2.zero;
            UiFactory.MarkIgnoreAtomLayout(portalHostGo);
        }

        private void BuildFilterBar(Transform parent, int layer)
        {
            GameObject barGo = UiFactory.CreateRect("FilterBar", parent, layer);
            _filterBarRt = barGo.GetComponent<RectTransform>();
            UiFactory.AddBackground(barGo, UiStyle.BarBg, true);
            UiFactory.AddBorder(barGo, UiStyle.BorderGold);

            LayoutElement barLe = barGo.AddComponent<LayoutElement>();
            barLe.flexibleWidth = 1f;
            barLe.flexibleHeight = 0f;

            VerticalLayoutGroup barVlg = barGo.AddComponent<VerticalLayoutGroup>();
            barVlg.childAlignment = TextAnchor.UpperLeft;
            barVlg.spacing = 6f;
            barVlg.padding = new RectOffset(14, 14, 8, 8);
            barVlg.childControlWidth = true;
            barVlg.childControlHeight = false;
            barVlg.childForceExpandWidth = true;
            barVlg.childForceExpandHeight = false;

            ContentSizeFitter barCsf = barGo.AddComponent<ContentSizeFitter>();
            barCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            barCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Row 1: <Town> <Talent> <☑ Include Unactivated> <Name Search> <Sorting> [Reset] [Count]
            GameObject row1 = UiFactory.CreateRect("Row1", barGo.transform, layer);
            row1.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 38f);
            UiFactory.SetLayoutSize(row1, -1f, -1f, 38f, 38f, 1f);
            HorizontalLayoutGroup r1 = row1.AddComponent<HorizontalLayoutGroup>();
            r1.childAlignment = TextAnchor.MiddleLeft;
            r1.spacing = 10f;
            r1.childControlWidth = true;
            r1.childControlHeight = false;
            r1.childForceExpandWidth = false;
            r1.childForceExpandHeight = false;

            UiFactory.CreateButton("BtnTownFilter", row1.transform, _style, "城鎮：全部 ▼", 168f, 36f, 15f,
                UiStyle.ControlBg, UiStyle.BorderSubtle, UiStyle.TextPrimary, ToggleTownPopup, out _townBtnText);

            UiFactory.CreateButton("BtnTalentFilter", row1.transform, _style, "天賦篩選 ▼", 156f, 36f, 15f,
                UiStyle.ControlBg, UiStyle.BorderGold, UiStyle.TextGold, ToggleTalentPopup, out _talentBtnText);

            TextMeshProUGUI unusedUnactMark;
            TextMeshProUGUI unusedUnactLabel;
            UiFactory.CreateCheckbox("ChkIncludeUnactivated", row1.transform, _style, "含未激活修士", 142f, 36f, 15f,
                _query.IncludeUnactivated, OnIncludeUnactivatedChanged,
                out _unactivatedBox, out unusedUnactMark, out unusedUnactLabel);

            _nameInput = UiFactory.CreateInputField("InputNpcName", row1.transform, _style,
                "搜尋修士名稱…", 0f, 36f, 15f, OnNpcNameInputChanged);

            UiFactory.CreateButton("BtnSort", row1.transform, _style, "排序：修為境界 ▼", 174f, 36f, 15f,
                UiStyle.ControlBg, UiStyle.BorderSubtle, UiStyle.TextPrimary, ToggleSortPopup, out _sortBtnText);

            TextMeshProUGUI unusedResetText;
            UiFactory.CreateButton("BtnReset", row1.transform, _style, "重置", 68f, 36f, 15f,
                new Color(0.24f, 0.16f, 0.16f, 0.95f), UiStyle.BorderSubtle, UiStyle.TextPrimary,
                OnResetClicked, out unusedResetText);

            GameObject countHost = UiFactory.CreateRect("CountHost", row1.transform, layer);
            countHost.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 36f);
            UiFactory.SetLayoutSize(countHost, 100f, 120f, 36f, 36f, 0f);
            _countText = UiFactory.CreateText("CountText", countHost.transform, _style,
                "0 位", 14f, UiStyle.TextMuted, TextAlignmentOptions.MidlineRight, false);

            // Row 2: [☐ 同時符合] + <Selected Talent Chips> (shown only when >= 1 talent selected)
            _chipsRowGo = UiFactory.CreateRect("Row2_TalentChips", barGo.transform, layer);
            _chipsRowGo.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 32f);
            UiFactory.SetLayoutSize(_chipsRowGo, -1f, -1f, 32f, 32f, 1f);
            HorizontalLayoutGroup r2 = _chipsRowGo.AddComponent<HorizontalLayoutGroup>();
            r2.childAlignment = TextAnchor.MiddleLeft;
            r2.spacing = 8f;
            r2.childControlWidth = false;
            r2.childControlHeight = false;
            r2.childForceExpandWidth = false;
            r2.childForceExpandHeight = false;

            TextMeshProUGUI unusedMatchAllMark;
            TextMeshProUGUI unusedMatchAllLabel;
            Button matchAllBtn = UiFactory.CreateCheckbox("ChkMatchAll", _chipsRowGo.transform, _style,
                "同時符合", 96f, 30f, 14f, _query.MatchAllTalents, OnMatchAllChanged,
                out _matchAllBox, out unusedMatchAllMark, out unusedMatchAllLabel);
            _matchAllCheckboxGo = matchAllBtn.gameObject;
            _matchAllCheckboxGo.SetActive(false);

            GameObject chipsHost = UiFactory.CreateRect("ChipsFlow", _chipsRowGo.transform, layer);
            _chipsContainerRt = chipsHost.GetComponent<RectTransform>();
            _chipsContainerRt.sizeDelta = new Vector2(1050f, 30f);
            HorizontalLayoutGroup chipsHlg = chipsHost.AddComponent<HorizontalLayoutGroup>();
            chipsHlg.childAlignment = TextAnchor.MiddleLeft;
            chipsHlg.spacing = 6f;
            chipsHlg.childControlWidth = false;
            chipsHlg.childControlHeight = false;
            chipsHlg.childForceExpandWidth = false;
            chipsHlg.childForceExpandHeight = false;

            _chipsRowGo.SetActive(false);
        }

        private void BuildPaginationBar(Transform parent, int layer)
        {
            _paginationBarGo = UiFactory.CreateRect("PaginationBar", parent, layer);
            LayoutElement ple = UiFactory.SetLayoutSize(_paginationBarGo, -1f, -1f, PaginationBarHeight, PaginationBarHeight, 1f);
            ple.flexibleHeight = 0f;
            UiFactory.AddBackground(_paginationBarGo, UiStyle.BarBg, true);
            UiFactory.AddBorder(_paginationBarGo, UiStyle.BorderSubtle);

            HorizontalLayoutGroup hlg = _paginationBarGo.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 18f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            TextMeshProUGUI unusedPrev;
            _prevPageBtn = UiFactory.CreateButton("BtnPrevPage", _paginationBarGo.transform, _style,
                "◀ 上一頁", 104f, 30f, 14f, UiStyle.ControlBg, UiStyle.BorderSubtle, UiStyle.TextPrimary,
                delegate { ChangePage(-1); }, out unusedPrev);

            GameObject infoHost = UiFactory.CreateRect("PageInfoHost", _paginationBarGo.transform, layer);
            infoHost.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 30f);
            _pageInfoText = UiFactory.CreateText("PageInfoText", infoHost.transform, _style,
                "第 1 / 1 頁", 15f, UiStyle.TextGold, TextAlignmentOptions.Center, false);

            TextMeshProUGUI unusedNext;
            _nextPageBtn = UiFactory.CreateButton("BtnNextPage", _paginationBarGo.transform, _style,
                "下一頁 ▶", 104f, 30f, 14f, UiStyle.ControlBg, UiStyle.BorderSubtle, UiStyle.TextPrimary,
                delegate { ChangePage(1); }, out unusedNext);

            _paginationBarGo.SetActive(false);
        }

        private void BuildPopupBackdropAndPopups(int layer)
        {
            _popupBackdropGo = UiFactory.CreateRect("PopupBackdrop", _rootGo.transform, layer);
            RectTransform brt = _popupBackdropGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            UiFactory.AddBackground(_popupBackdropGo, new Color(0f, 0f, 0f, 0.25f), true);
            Button bdBtn = _popupBackdropGo.AddComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>((Action)CloseAllPopups));
            _popupBackdropGo.SetActive(false);

            float popupTopY = -(DefaultNavbarHeight + 68f);

            // 1. Town Dropdown Popup (with scrollbar)
            _townPopupGo = UiFactory.CreateRect("TownPopup", _rootGo.transform, layer);
            _townPopupRt = _townPopupGo.GetComponent<RectTransform>();
            _townPopupRt.anchorMin = new Vector2(0f, 1f);
            _townPopupRt.anchorMax = new Vector2(0f, 1f);
            _townPopupRt.pivot = new Vector2(0f, 1f);
            _townPopupRt.anchoredPosition = new Vector2(HorizontalMargin + 14f, popupTopY);
            _townPopupRt.sizeDelta = new Vector2(260f, 380f);
            UiFactory.AddBackground(_townPopupGo, UiStyle.PopupBg, true);
            UiFactory.AddBorder(_townPopupGo, UiStyle.BorderGold);
            UiFactory.CreateScrollView("TownScroll", _townPopupGo.transform, new Color(0f, 0f, 0f, 0f), out _townListContent);
            _townPopupGo.SetActive(false);

            // 2. Multi-Select Talent Picker Popup (Quality + Usage Category tabs + visible scrollbar)
            _talentPopupGo = UiFactory.CreateRect("TalentPopup", _rootGo.transform, layer);
            _talentPopupRt = _talentPopupGo.GetComponent<RectTransform>();
            _talentPopupRt.anchorMin = new Vector2(0f, 1f);
            _talentPopupRt.anchorMax = new Vector2(0f, 1f);
            _talentPopupRt.pivot = new Vector2(0f, 1f);
            _talentPopupRt.anchoredPosition = new Vector2(HorizontalMargin + 192f, popupTopY);
            _talentPopupRt.sizeDelta = new Vector2(590f, 510f);
            UiFactory.AddBackground(_talentPopupGo, UiStyle.PopupBg, true);
            UiFactory.AddBorder(_talentPopupGo, UiStyle.BorderGold);

            GameObject header = UiFactory.CreateRect("TalentPopupHeader", _talentPopupGo.transform, layer);
            RectTransform hrt = header.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.offsetMin = new Vector2(10f, -120f);
            hrt.offsetMax = new Vector2(-10f, -8f);
            VerticalLayoutGroup hvlg = header.AddComponent<VerticalLayoutGroup>();
            hvlg.spacing = 6f;
            hvlg.childControlWidth = true;
            hvlg.childControlHeight = false;
            hvlg.childForceExpandWidth = true;
            hvlg.childForceExpandHeight = false;

            GameObject topSub = UiFactory.CreateRect("TopSub", header.transform, layer);
            topSub.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 34f);
            UiFactory.SetLayoutSize(topSub, -1f, -1f, 34f, 34f, 1f);
            HorizontalLayoutGroup tsh = topSub.AddComponent<HorizontalLayoutGroup>();
            tsh.spacing = 8f;
            tsh.childAlignment = TextAnchor.MiddleLeft;
            tsh.childControlWidth = true;
            tsh.childControlHeight = false;
            tsh.childForceExpandWidth = false;
            tsh.childForceExpandHeight = false;

            _talentSearchInput = UiFactory.CreateInputField("TalentSearchInput", topSub.transform, _style,
                "搜尋天賦名稱或效果關鍵字…", 0f, 32f, 14f, OnTalentPopupSearchChanged);

            TextMeshProUGUI unusedHideZeroMark;
            TextMeshProUGUI unusedHideZeroLbl;
            UiFactory.CreateCheckbox("ChkHideZero", topSub.transform, _style, "隱藏無修士天賦", 142f, 32f, 13f,
                _talentPopupHideZero, OnTalentPopupHideZeroChanged,
                out _talentHideZeroBox, out unusedHideZeroMark, out unusedHideZeroLbl);

            TextMeshProUGUI unusedClearTal;
            UiFactory.CreateButton("BtnClearTalents", topSub.transform, _style, "清空已選", 78f, 32f, 13f,
                UiStyle.ControlBg, UiStyle.BorderSubtle, UiStyle.TextPrimary,
                delegate
                {
                    _query.SelectedTalentIds.Clear();
                    _query.PageIndex = 0;
                    RebuildTalentPopupList();
                    RefreshSearchResults(false);
                }, out unusedClearTal);

            // Quality quick tabs row
            GameObject qRow = UiFactory.CreateRect("QualityTabs", header.transform, layer);
            qRow.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 30f);
            UiFactory.SetLayoutSize(qRow, -1f, -1f, 30f, 30f, 1f);
            HorizontalLayoutGroup qh = qRow.AddComponent<HorizontalLayoutGroup>();
            qh.spacing = 6f;
            qh.childAlignment = TextAnchor.MiddleLeft;
            qh.childControlWidth = false;
            qh.childControlHeight = false;
            qh.childForceExpandWidth = false;
            qh.childForceExpandHeight = false;

            AddQualityTab(qRow.transform, 0, "全部品質", "#F2EBD9", 84f);
            AddQualityTab(qRow.transform, 5, "紅", "#E3534D", 58f);
            AddQualityTab(qRow.transform, 4, "金", "#E6B44C", 58f);
            AddQualityTab(qRow.transform, 3, "紫", "#B673E8", 58f);
            AddQualityTab(qRow.transform, 2, "藍", "#5AA9E6", 58f);
            AddQualityTab(qRow.transform, 1, "綠", "#6AC47E", 58f);

            // Usage Category tabs row (live TbNpcTalent.category 1..6)
            GameObject cRow = UiFactory.CreateRect("CategoryTabs", header.transform, layer);
            cRow.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 30f);
            UiFactory.SetLayoutSize(cRow, -1f, -1f, 30f, 30f, 1f);
            HorizontalLayoutGroup ch = cRow.AddComponent<HorizontalLayoutGroup>();
            ch.spacing = 6f;
            ch.childAlignment = TextAnchor.MiddleLeft;
            ch.childControlWidth = false;
            ch.childControlHeight = false;
            ch.childForceExpandWidth = false;
            ch.childForceExpandHeight = false;

            AddCategoryTab(cRow.transform, 0, "全部分類", 84f);
            AddCategoryTab(cRow.transform, 1, "戰鬥", 66f);
            AddCategoryTab(cRow.transform, 2, "技藝", 66f);
            AddCategoryTab(cRow.transform, 3, "探索", 66f);
            AddCategoryTab(cRow.transform, 4, "商貿", 66f);
            AddCategoryTab(cRow.transform, 5, "社交", 66f);
            AddCategoryTab(cRow.transform, 6, "性格", 66f);

            GameObject listHost = UiFactory.CreateRect("TalentListHost", _talentPopupGo.transform, layer);
            RectTransform lhrt = listHost.GetComponent<RectTransform>();
            lhrt.anchorMin = Vector2.zero;
            lhrt.anchorMax = Vector2.one;
            lhrt.offsetMin = new Vector2(6f, 8f);
            lhrt.offsetMax = new Vector2(-6f, -126f);
            UiFactory.CreateScrollView("TalentScroll", listHost.transform, new Color(0f, 0f, 0f, 0f), out _talentListContent);
            _talentPopupGo.SetActive(false);

            // 3. Sort Dropdown Popup
            _sortPopupGo = UiFactory.CreateRect("SortPopup", _rootGo.transform, layer);
            _sortPopupRt = _sortPopupGo.GetComponent<RectTransform>();
            _sortPopupRt.anchorMin = new Vector2(1f, 1f);
            _sortPopupRt.anchorMax = new Vector2(1f, 1f);
            _sortPopupRt.pivot = new Vector2(1f, 1f);
            _sortPopupRt.anchoredPosition = new Vector2(-(HorizontalMargin + 210f), popupTopY);
            _sortPopupRt.sizeDelta = new Vector2(184f, 126f);
            UiFactory.AddBackground(_sortPopupGo, UiStyle.PopupBg, true);
            UiFactory.AddBorder(_sortPopupGo, UiStyle.BorderGold);

            VerticalLayoutGroup svlg = _sortPopupGo.AddComponent<VerticalLayoutGroup>();
            svlg.spacing = 4f;
            svlg.padding = new RectOffset(6, 6, 6, 6);
            svlg.childControlWidth = true;
            svlg.childControlHeight = false;
            svlg.childForceExpandWidth = true;
            svlg.childForceExpandHeight = false;

            AddSortOptionButton(NpcSortMode.RealmDesc, "修為境界（高→低）");
            AddSortOptionButton(NpcSortMode.TalentQualityDesc, "天賦品質（高→低）");
            AddSortOptionButton(NpcSortMode.IntimacyDesc, "好感度（高→低）");
            _sortPopupGo.SetActive(false);
        }

        private float MeasureNavbarHeight()
        {
            try
            {
                if (_pausePanel != null && _pausePanel.TabBar != null && _rootRt != null)
                {
                    RectTransform tabRt = _pausePanel.TabBar.GetComponent<RectTransform>();
                    if (tabRt != null)
                    {
                        Vector3 worldBottom = tabRt.TransformPoint(new Vector3(0f, tabRt.rect.yMin, 0f));
                        Vector3 localBottom = _rootRt.InverseTransformPoint(worldBottom);
                        float topEdge = _rootRt.rect.yMax;
                        float distFromTop = topEdge - localBottom.y;
                        if (distFromTop >= 48f && distFromTop <= 180f)
                        {
                            return distFromTop + 12f;
                        }
                    }
                }
            }
            catch { }
            return DefaultNavbarHeight;
        }

        private void UpdateNavbarSpacerAndCardSize()
        {
            float navH = MeasureNavbarHeight();
            if (_navbarSpacerLe != null)
            {
                _navbarSpacerLe.minHeight = navH;
                _navbarSpacerLe.preferredHeight = navH;
            }

            UpdatePopupAnchorPositions();

            if (_cardGridLayout != null && _rootRt != null)
            {
                float rootW = _rootRt.rect.width > 400f ? _rootRt.rect.width : 1920f;
                float availW = rootW - (HorizontalMargin * 2f) - 28f;
                float targetW = Mathf.Floor((availW - (GridColumns - 1) * CardSpacingX) / GridColumns);
                targetW = Mathf.Clamp(targetW, 240f, 360f);
                _cardGridLayout.cellSize = new Vector2(targetW, _nativeCardHeight);
            }
        }

        private void UpdatePopupAnchorPositions()
        {
            float popupTopY = -(MeasureNavbarHeight() + 68f);
            if (_filterBarRt != null && _rootRt != null)
            {
                try
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_filterBarRt);
                    Vector3 worldBottom = _filterBarRt.TransformPoint(new Vector3(0f, _filterBarRt.rect.yMin, 0f));
                    Vector3 localBottom = _rootRt.InverseTransformPoint(worldBottom);
                    float distFromTop = _rootRt.rect.yMax - localBottom.y;
                    if (distFromTop > 80f && distFromTop < 320f)
                    {
                        popupTopY = -(distFromTop + 4f);
                    }
                }
                catch { }
            }

            if (_townPopupRt != null) _townPopupRt.anchoredPosition = new Vector2(HorizontalMargin + 14f, popupTopY);
            if (_talentPopupRt != null) _talentPopupRt.anchoredPosition = new Vector2(HorizontalMargin + 192f, popupTopY);
            if (_sortPopupRt != null) _sortPopupRt.anchoredPosition = new Vector2(-(HorizontalMargin + 210f), popupTopY);
        }

        private void AddQualityTab(Transform parent, int qualityValue, string label, string hex, float width)
        {
            int capturedQ = qualityValue;
            Color qColor = UiFactory.ParseHexColor(hex, UiStyle.TextPrimary);
            TextMeshProUGUI unusedQTxt;
            Button qBtn = UiFactory.CreateButton("QTab_" + capturedQ, parent, _style,
                label, width, 28f, 13f,
                capturedQ == 0 ? UiStyle.ControlSelected : UiStyle.ControlBg,
                qColor, qColor,
                delegate
                {
                    _talentPopupQualityFilter = capturedQ;
                    UpdateQualityTabVisuals();
                    RebuildTalentPopupList();
                }, out unusedQTxt);
            _qualityTabImages[capturedQ] = qBtn.GetComponent<Image>();
        }

        private void AddCategoryTab(Transform parent, int categoryValue, string label, float width)
        {
            int capturedC = categoryValue;
            TextMeshProUGUI unusedCTxt;
            Button cBtn = UiFactory.CreateButton("CTab_" + capturedC, parent, _style,
                label, width, 28f, 13f,
                capturedC == 0 ? UiStyle.ControlSelected : UiStyle.ControlBg,
                UiStyle.BorderSubtle, UiStyle.TextPrimary,
                delegate
                {
                    _talentPopupCategoryFilter = capturedC;
                    UpdateCategoryTabVisuals();
                    RebuildTalentPopupList();
                }, out unusedCTxt);
            _categoryTabImages[capturedC] = cBtn.GetComponent<Image>();
        }

        private void AddSortOptionButton(NpcSortMode mode, string label)
        {
            NpcSortMode captured = mode;
            TextMeshProUGUI txt;
            UiFactory.CreateButton("SortOpt_" + (int)mode, _sortPopupGo.transform, _style,
                label, 170f, 34f, 14f, UiStyle.ControlBg, UiStyle.BorderSubtle, UiStyle.TextPrimary,
                delegate
                {
                    _query.SortMode = captured;
                    _query.PageIndex = 0;
                    UpdateSortButtonText();
                    CloseAllPopups();
                    RefreshSearchResults(false);
                }, out txt);
        }

        private void UpdateQualityTabVisuals()
        {
            foreach (KeyValuePair<int, Image> kv in _qualityTabImages)
            {
                if (kv.Value != null)
                {
                    kv.Value.color = kv.Key == _talentPopupQualityFilter
                        ? UiStyle.ControlSelected
                        : UiStyle.ControlBg;
                }
            }
        }

        private void UpdateCategoryTabVisuals()
        {
            foreach (KeyValuePair<int, Image> kv in _categoryTabImages)
            {
                if (kv.Value != null)
                {
                    kv.Value.color = kv.Key == _talentPopupCategoryFilter
                        ? UiStyle.ControlSelected
                        : UiStyle.ControlBg;
                }
            }
        }

        private void CloseAllPopups()
        {
            if (_popupBackdropGo != null) _popupBackdropGo.SetActive(false);
            if (_townPopupGo != null) _townPopupGo.SetActive(false);
            if (_talentPopupGo != null) _talentPopupGo.SetActive(false);
            if (_sortPopupGo != null) _sortPopupGo.SetActive(false);
            if (_talentSearchInput != null && _talentSearchInput.isFocused)
                _talentSearchInput.DeactivateInputField();
        }

        private void ToggleTownPopup()
        {
            bool wasOpen = _townPopupGo != null && _townPopupGo.activeSelf;
            CloseAllPopups();
            if (wasOpen || _townPopupGo == null) return;

            UpdatePopupAnchorPositions();
            RebuildTownPopupList();
            if (_popupBackdropGo != null) { _popupBackdropGo.SetActive(true); _popupBackdropGo.transform.SetAsLastSibling(); }
            _townPopupGo.SetActive(true);
            _townPopupGo.transform.SetAsLastSibling();
        }

        private void ToggleTalentPopup()
        {
            bool wasOpen = _talentPopupGo != null && _talentPopupGo.activeSelf;
            CloseAllPopups();
            if (wasOpen || _talentPopupGo == null) return;

            UpdatePopupAnchorPositions();
            RebuildTalentPopupList();
            if (_popupBackdropGo != null) { _popupBackdropGo.SetActive(true); _popupBackdropGo.transform.SetAsLastSibling(); }
            _talentPopupGo.SetActive(true);
            _talentPopupGo.transform.SetAsLastSibling();
        }

        private void ToggleSortPopup()
        {
            bool wasOpen = _sortPopupGo != null && _sortPopupGo.activeSelf;
            CloseAllPopups();
            if (wasOpen || _sortPopupGo == null) return;

            UpdatePopupAnchorPositions();
            if (_popupBackdropGo != null) { _popupBackdropGo.SetActive(true); _popupBackdropGo.transform.SetAsLastSibling(); }
            _sortPopupGo.SetActive(true);
            _sortPopupGo.transform.SetAsLastSibling();
        }

        private void RebuildTownPopupList()
        {
            if (_townListContent == null) return;
            UiFactory.ClearChildren(_townListContent);

            AddTownPopupRow(string.Empty, string.Format("全部城鎮 ({0})", _index.TotalIndexedNpcs),
                string.IsNullOrEmpty(_query.SelectedTownKey));

            IList<TownOption> towns = _index.TownOptions;
            for (int i = 0; i < towns.Count; i++)
            {
                TownOption opt = towns[i];
                bool selected = string.Equals(_query.SelectedTownKey, opt.Key, StringComparison.Ordinal);
                AddTownPopupRow(opt.Key, string.Format("{0} ({1})", opt.DisplayName, opt.NpcCount), selected);
            }
        }

        private void AddTownPopupRow(string townKey, string label, bool selected)
        {
            string capturedKey = townKey;
            TextMeshProUGUI txt;
            UiFactory.CreateButton("TownRow_" + townKey, _townListContent, _style,
                label, 228f, 32f, 14f,
                selected ? UiStyle.ControlSelected : UiStyle.ControlBg,
                selected ? UiStyle.BorderGold : UiStyle.BorderSubtle,
                selected ? UiStyle.TextGold : UiStyle.TextPrimary,
                delegate
                {
                    _query.SelectedTownKey = capturedKey;
                    _query.PageIndex = 0;
                    UpdateTownButtonText();
                    CloseAllPopups();
                    RefreshSearchResults(false);
                }, out txt);
            if (txt != null) txt.alignment = TextAlignmentOptions.MidlineLeft;
        }

        private void RebuildTalentPopupList()
        {
            if (_talentListContent == null) return;
            UiFactory.ClearChildren(_talentListContent);

            string kw = _talentSearchInput != null && _talentSearchInput.text != null
                ? _talentSearchInput.text.Trim().ToLowerInvariant()
                : string.Empty;
            bool hasKw = !string.IsNullOrEmpty(kw);

            IList<TalentCatalogEntry> talents = _index.SortedTalents;
            int shown = 0;
            for (int i = 0; i < talents.Count; i++)
            {
                TalentCatalogEntry entry = talents[i];
                if (_talentPopupQualityFilter > 0 && entry.Quality != _talentPopupQualityFilter)
                    continue;
                if (_talentPopupCategoryFilter > 0 && entry.Category != _talentPopupCategoryFilter)
                    continue;
                if (_talentPopupHideZero && entry.HolderCount <= 0 && !_query.SelectedTalentIds.Contains(entry.Id))
                    continue;
                if (hasKw && entry.SearchBlob.IndexOf(kw, StringComparison.Ordinal) < 0)
                    continue;

                AddTalentPopupRow(entry);
                shown++;
            }

            if (shown == 0)
            {
                GameObject emptyGo = UiFactory.CreateRect("EmptyTalentHint", _talentListContent, _rootGo.layer);
                emptyGo.GetComponent<RectTransform>().sizeDelta = new Vector2(520f, 36f);
                UiFactory.CreateText("EmptyTxt", emptyGo.transform, _style,
                    "找不到符合條件的天賦", 14f, UiStyle.TextMuted, TextAlignmentOptions.Center, false);
            }
        }

        private void AddTalentPopupRow(TalentCatalogEntry entry)
        {
            int tid = entry.Id;
            bool selected = _query.SelectedTalentIds.Contains(tid);
            Color qColor = UiFactory.ParseHexColor(entry.QualityColorHex, UiStyle.TextPrimary);

            string mark = selected ? "[✓]" : "[  ]";
            string shortDesc = entry.EffectDesc;
            if (!string.IsNullOrEmpty(shortDesc) && shortDesc.Length > 34)
                shortDesc = shortDesc.Substring(0, 34) + "…";

            string catLabel = GetCategoryShortLabel(entry.Category);
            string line = string.Format("{0} <color=#A69A82>[{1}]</color> <color={2}><b>{3}</b></color> ({4}人)  <color=#B0ACA2>{5}</color>",
                mark, catLabel, entry.QualityColorHex, entry.Name, entry.HolderCount, shortDesc);

            TextMeshProUGUI txt;
            Button btn = UiFactory.CreateButton("TalentRow_" + tid, _talentListContent, _style,
                line, 548f, 34f, 14f,
                selected ? UiStyle.ControlSelected : UiStyle.ControlBg,
                selected ? qColor : UiStyle.BorderSubtle,
                UiStyle.TextPrimary,
                delegate
                {
                    if (_query.SelectedTalentIds.Contains(tid))
                        _query.SelectedTalentIds.Remove(tid);
                    else
                        _query.SelectedTalentIds.Add(tid);

                    _query.PageIndex = 0;
                    RebuildTalentPopupList();
                    RefreshSearchResults(false);
                }, out txt);

            if (txt != null)
            {
                txt.alignment = TextAlignmentOptions.MidlineLeft;
                txt.richText = true;
            }
            UiFactory.SetLayoutSize(btn.gameObject, 530f, 548f, 34f, 34f, 1f);
        }

        private static string GetCategoryShortLabel(int category)
        {
            switch (category)
            {
                case 1: return "戰鬥";
                case 2: return "技藝";
                case 3: return "探索";
                case 4: return "商貿";
                case 5: return "社交";
                case 6: return "性格";
                default: return "其他";
            }
        }

        private void RebuildTalentChipsRow()
        {
            if (_chipsRowGo == null || _chipsContainerRt == null) return;
            UiFactory.ClearChildren(_chipsContainerRt);

            int count = _query.SelectedTalentIds.Count;
            bool showChips = count > 0;
            _chipsRowGo.SetActive(showChips);

            if (_matchAllCheckboxGo != null)
            {
                _matchAllCheckboxGo.SetActive(count >= 2);
                UiFactory.UpdateCheckboxVisual(_matchAllBox, null, _query.MatchAllTalents);
            }

            if (showChips)
            {
                List<TalentCatalogEntry> selectedEntries = new List<TalentCatalogEntry>();
                foreach (int tid in _query.SelectedTalentIds)
                {
                    TalentCatalogEntry meta;
                    if (_index.TryGetTalent(tid, out meta))
                        selectedEntries.Add(meta);
                }
                selectedEntries.Sort(delegate(TalentCatalogEntry a, TalentCatalogEntry b)
                {
                    int cmp = b.Quality.CompareTo(a.Quality);
                    return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
                });

                for (int i = 0; i < selectedEntries.Count; i++)
                {
                    TalentCatalogEntry meta = selectedEntries[i];
                    int capturedId = meta.Id;
                    Color qColor = UiFactory.ParseHexColor(meta.QualityColorHex, UiStyle.TextGold);
                    float chipW = Mathf.Clamp(36f + meta.Name.Length * 15f, 76f, 190f);
                    TextMeshProUGUI chipTxt;
                    UiFactory.CreateButton("Chip_" + capturedId, _chipsContainerRt, _style,
                        meta.Name + " ×", chipW, 28f, 13f,
                        new Color(qColor.r * 0.28f, qColor.g * 0.28f, qColor.b * 0.28f, 0.95f),
                        qColor, qColor,
                        delegate
                        {
                            _query.SelectedTalentIds.Remove(capturedId);
                            _query.PageIndex = 0;
                            RefreshSearchResults(false);
                        }, out chipTxt);
                }
            }

            if (_talentBtnText != null)
            {
                _talentBtnText.text = count > 0
                    ? string.Format("天賦篩選 ({0}) ▼", count)
                    : "天賦篩選 ▼";
            }

            UpdatePopupAnchorPositions();
        }

        private void UpdateTownButtonText()
        {
            if (_townBtnText == null) return;
            if (string.IsNullOrEmpty(_query.SelectedTownKey))
            {
                _townBtnText.text = "城鎮：全部 ▼";
                return;
            }

            IList<TownOption> towns = _index.TownOptions;
            for (int i = 0; i < towns.Count; i++)
            {
                if (string.Equals(towns[i].Key, _query.SelectedTownKey, StringComparison.Ordinal))
                {
                    _townBtnText.text = "城鎮：" + towns[i].DisplayName + " ▼";
                    return;
                }
            }
            _townBtnText.text = "城鎮：全部 ▼";
        }

        private void UpdateSortButtonText()
        {
            if (_sortBtnText == null) return;
            switch (_query.SortMode)
            {
                case NpcSortMode.TalentQualityDesc:
                    _sortBtnText.text = "排序：天賦品質 ▼";
                    break;
                case NpcSortMode.IntimacyDesc:
                    _sortBtnText.text = "排序：好感度 ▼";
                    break;
                default:
                    _sortBtnText.text = "排序：修為境界 ▼";
                    break;
            }
        }

        private void OnIncludeUnactivatedChanged(bool isChecked)
        {
            _query.IncludeUnactivated = isChecked;
            _query.PageIndex = 0;
            RefreshSearchResults(true);
        }

        private void OnMatchAllChanged(bool isChecked)
        {
            _query.MatchAllTalents = isChecked;
            _query.PageIndex = 0;
            RefreshSearchResults(false);
        }

        private void OnNpcNameInputChanged(string value)
        {
            if (_suppressNameCallback) return;
            _query.NpcNameQuery = value != null ? value : string.Empty;
            _nameDebouncePending = true;
            _nameDebounceTime = Time.unscaledTime + NameSearchDebounceSec;
        }

        private void OnTalentPopupSearchChanged(string value)
        {
            if (_suppressTalentSearchCallback) return;
            RebuildTalentPopupList();
        }

        private void OnTalentPopupHideZeroChanged(bool isChecked)
        {
            _talentPopupHideZero = isChecked;
            RebuildTalentPopupList();
        }

        private void OnResetClicked()
        {
            _query.Reset(Plugin.GetDefaultIncludeUnactivated());

            _suppressNameCallback = true;
            if (_nameInput != null) _nameInput.text = string.Empty;
            _suppressNameCallback = false;
            _nameDebouncePending = false;

            _suppressTalentSearchCallback = true;
            if (_talentSearchInput != null) _talentSearchInput.text = string.Empty;
            _suppressTalentSearchCallback = false;

            _talentPopupQualityFilter = 0;
            _talentPopupCategoryFilter = 0;
            _talentPopupHideZero = true;
            UpdateQualityTabVisuals();
            UpdateCategoryTabVisuals();
            UiFactory.UpdateCheckboxVisual(_talentHideZeroBox, null, _talentPopupHideZero);

            UiFactory.UpdateCheckboxVisual(_unactivatedBox, null, _query.IncludeUnactivated);
            UiFactory.UpdateCheckboxVisual(_matchAllBox, null, _query.MatchAllTalents);
            UpdateTownButtonText();
            UpdateSortButtonText();
            CloseAllPopups();
            RefreshSearchResults(true);
        }

        private void ChangePage(int delta)
        {
            int pageSize = Plugin.GetPageSize();
            int totalPages = Math.Max(1, (_lastResults.Count + pageSize - 1) / pageSize);
            int next = _query.PageIndex + delta;
            if (next < 0) next = 0;
            if (next >= totalPages) next = totalPages - 1;
            if (next != _query.PageIndex)
            {
                _query.PageIndex = next;
                BindCurrentPageToCards();
            }
        }

        internal void RefreshSearchResults(bool forceRebuildIndex)
        {
            if (!_assetsReady || _allyCardTemplate == null) return;

            try
            {
                bool includePreview = Plugin.IncludePreviewOnlyTalents != null && Plugin.IncludePreviewOnlyTalents.Value;
                _index.EnsureBuilt(_query.IncludeUnactivated, includePreview, forceRebuildIndex);

                if (!string.IsNullOrEmpty(_query.SelectedTownKey))
                {
                    bool foundTown = false;
                    IList<TownOption> towns = _index.TownOptions;
                    for (int i = 0; i < towns.Count; i++)
                    {
                        if (string.Equals(towns[i].Key, _query.SelectedTownKey, StringComparison.Ordinal))
                        {
                            foundTown = true;
                            break;
                        }
                    }
                    if (!foundTown) _query.SelectedTownKey = string.Empty;
                }

                UpdateTownButtonText();
                UpdateSortButtonText();
                RebuildTalentChipsRow();

                if (!_query.HasActiveFilter())
                {
                    _lastResults = new List<NpcSearchRecord>();
                    _lastResultIds.Clear();
                    if (_countText != null) _countText.text = "0 位";
                    if (_emptyPromptText != null)
                        _emptyPromptText.text = "請選擇城鎮、天賦或輸入修士名稱以開始搜尋";
                }
                else
                {
                    _lastResults = _index.Query(_query);
                    _lastResultIds.Clear();
                    for (int i = 0; i < _lastResults.Count; i++)
                    {
                        _lastResultIds.Add(_lastResults[i].NpcCfgId);
                    }

                    if (_countText != null)
                        _countText.text = string.Format("找到 {0} 位", _lastResults.Count);
                    if (_emptyPromptText != null)
                        _emptyPromptText.text = "找不到符合條件的修士";
                }

                BindCurrentPageToCards();
            }
            catch (Exception ex)
            {
                if (Plugin.LogSource != null) Plugin.LogSource.LogError("RefreshSearchResults failed: " + ex);
            }
        }

        private void BindCurrentPageToCards()
        {
            int pageSize = Plugin.GetPageSize();
            int total = _lastResults.Count;
            int totalPages = Math.Max(1, (total + pageSize - 1) / pageSize);
            if (_query.PageIndex >= totalPages) _query.PageIndex = totalPages - 1;
            if (_query.PageIndex < 0) _query.PageIndex = 0;

            int start = _query.PageIndex * pageSize;
            int end = Math.Min(total, start + pageSize);
            int visibleCount = Math.Max(0, end - start);

            NpcRelationManager relMgr = NpcRelationManager.Instance;

            Il2CppSystem.Action<DaoAllyItem> onDetails = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<DaoAllyItem>>(
                (Action<DaoAllyItem>)delegate(DaoAllyItem item) { _commandHost.DetailsFor(item); });
            Il2CppSystem.Action<DaoAllyItem> onVisit = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<DaoAllyItem>>(
                (Action<DaoAllyItem>)delegate(DaoAllyItem item) { _commandHost.VisitFor(item); });
            Il2CppSystem.Action<DaoAllyItem> onRemove = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<DaoAllyItem>>(
                (Action<DaoAllyItem>)delegate(DaoAllyItem item) { _commandHost.RemoveFor(item); });

            int boundSlot = 0;
            for (int i = start; i < end; i++)
            {
                NpcModel npc = _lastResults[i].Model;
                if (npc == null) continue;
                try
                {
                    DaoAllyItem item = new DaoAllyItem(npc);
                    item.OnDetails = onDetails;
                    item.OnVisit = onVisit;
                    item.OnRemove = onRemove;

                    CardSlot slot = AcquireCardSlot(boundSlot);
                    if (slot == null) continue;

                    slot.BoundItem = item;
                    slot.CellGo.SetActive(true);
                    slot.Go.SetActive(true);
                    if (slot.View != null)
                    {
                        slot.View.SetRuntimeContext(item, _cardCommandCallerView, item);
                        slot.View.RefreshBindings();
                    }

                    // Resolve buttons lazily on first bind (after RefreshBindings populates button texts) and bind A1PointerClick directly.
                    EnsureCardButtonsResolved(slot);
                    RebindCardButtonClicks(slot);

                    // Re-point every A1Portal inside the card (including dynamically spawned talent pills) to our __UPFRootPortalHost
                    // so native NpcTalentTooltip hover popovers mount cleanly on top of the tab.
                    RebindCardPortals(slot.Go);

                    // Show 「解除同道」 ONLY on actual Dao Allies — set once per bind, zero per-frame polling.
                    bool isAlly = relMgr != null && relMgr.IsDaoAlly(item.Id);
                    if (slot.RemoveBtn != null)
                    {
                        slot.RemoveBtn.SetActive(isAlly);
                    }

                    if (slot.Rt != null)
                    {
                        LayoutRebuilder.ForceRebuildLayoutImmediate(slot.Rt);
                    }

                    boundSlot++;
                }
                catch (Exception ex)
                {
                    if (Plugin.LogSource != null)
                        Plugin.LogSource.LogWarning(string.Format("Skipping NPC {0} card bind: {1}", _lastResults[i].NpcIdValue, ex.Message));
                }
            }

            // Hide unused pooled card slots.
            for (int j = boundSlot; j < _cardPool.Count; j++)
            {
                if (_cardPool[j] != null)
                {
                    _cardPool[j].BoundItem = null;
                    if (_cardPool[j].CellGo != null) _cardPool[j].CellGo.SetActive(false);
                }
            }

            if (_portalHostRt != null)
            {
                _portalHostRt.SetAsLastSibling();
            }

            if (_cardScrollRect != null)
            {
                _cardScrollRect.gameObject.SetActive(boundSlot > 0);
                _cardScrollRect.verticalNormalizedPosition = 1f;
            }
            if (_emptyPromptGo != null)
            {
                _emptyPromptGo.SetActive(boundSlot == 0);
            }

            if (_paginationBarGo != null)
            {
                bool showPaging = totalPages > 1;
                _paginationBarGo.SetActive(showPaging);
                if (showPaging)
                {
                    if (_pageInfoText != null)
                        _pageInfoText.text = string.Format("第 {0} / {1} 頁（共 {2} 位）", _query.PageIndex + 1, totalPages, total);
                    if (_prevPageBtn != null) _prevPageBtn.interactable = _query.PageIndex > 0;
                    if (_nextPageBtn != null) _nextPageBtn.interactable = _query.PageIndex < totalPages - 1;
                }
            }
        }

        private CardSlot AcquireCardSlot(int index)
        {
            while (_cardPool.Count <= index)
            {
                // Lightweight fixed-size cell host sized by GridLayoutGroup to exact (cellW, 398),
                // matching Frame#allyRow so AllyCard's PercentSizeBinding (height: 100%) resolves to 398px.
                GameObject cellGo = UiFactory.CreateRect("CardCell_" + _cardPool.Count, _cardGridContentRt, _rootGo.layer);

                GameObject clone = UnityEngine.Object.Instantiate<GameObject>(_allyCardTemplate, cellGo.transform, false);
                clone.name = "AllyCard_" + _cardPool.Count;
                RectTransform cloneRt = clone.GetComponent<RectTransform>();
                if (cloneRt != null)
                {
                    cloneRt.anchorMin = Vector2.zero;
                    cloneRt.anchorMax = Vector2.one;
                    cloneRt.offsetMin = Vector2.zero;
                    cloneRt.offsetMax = Vector2.zero;
                    cloneRt.localScale = Vector3.one;
                }

                CardSlot slot = new CardSlot();
                slot.CellGo = cellGo;
                slot.Go = clone;
                slot.Rt = cloneRt;
                slot.View = clone.GetComponent<UPFViewBase>();
                if (slot.View == null) slot.View = clone.GetComponentInChildren<UPFViewBase>(true);
                _cardPool.Add(slot);
            }
            return _cardPool[index];
        }

        private static void EnsureCardButtonsResolved(CardSlot slot)
        {
            if (slot == null || slot.ButtonsResolved || slot.Go == null) return;
            slot.ButtonsResolved = true;

            Transform root = slot.Go.transform;

            // Primary lookup: UPF A1ElementIdentity refs ("details", "visit", "remove").
            try
            {
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<A1ElementIdentity> ids =
                    root.GetComponentsInChildren<A1ElementIdentity>(true);
                if (ids != null)
                {
                    for (int i = 0; i < ids.Length; i++)
                    {
                        A1ElementIdentity id = ids[i];
                        if (id == null) continue;
                        if (slot.DetailsBtn == null && id.HasRef("details")) slot.DetailsBtn = id.gameObject;
                        if (slot.VisitBtn == null && id.HasRef("visit")) slot.VisitBtn = id.gameObject;
                        if (slot.RemoveBtn == null && id.HasRef("remove")) slot.RemoveBtn = id.gameObject;
                    }
                }
            }
            catch { }

            // Fallback 1: exact transform name match ("details", "visit", "remove").
            if (slot.DetailsBtn == null) slot.DetailsBtn = FindChildByName(root, "details");
            if (slot.VisitBtn == null) slot.VisitBtn = FindChildByName(root, "visit");
            if (slot.RemoveBtn == null) slot.RemoveBtn = FindChildByName(root, "remove");

            // Fallback 2: localized button label text -> nearest ancestor holding A1PointerClick.
            if (slot.VisitBtn == null || slot.RemoveBtn == null)
            {
                try
                {
                    Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<TMP_Text> texts =
                        root.GetComponentsInChildren<TMP_Text>(true);
                    if (texts != null)
                    {
                        for (int i = 0; i < texts.Length; i++)
                        {
                            TMP_Text txt = texts[i];
                            if (txt == null || string.IsNullOrEmpty(txt.text)) continue;
                            string t = txt.text.Trim();
                            if (slot.VisitBtn == null && (t == "拜访" || t == "拜訪"))
                            {
                                slot.VisitBtn = FindButtonRootForChild(txt.transform, root);
                            }
                            else if (slot.RemoveBtn == null && (t == "解除同道" || t == "解除"))
                            {
                                slot.RemoveBtn = FindButtonRootForChild(txt.transform, root);
                            }
                        }
                    }
                }
                catch { }
            }

            // Fallback 3: top-right magnifying-glass Details button (clickable icon button that is neither visit, remove, nor a talent pill).
            if (slot.DetailsBtn == null)
            {
                try
                {
                    Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<A1PointerClick> clicks =
                        root.GetComponentsInChildren<A1PointerClick>(true);
                    if (clicks != null)
                    {
                        for (int i = 0; i < clicks.Length; i++)
                        {
                            A1PointerClick pc = clicks[i];
                            if (pc == null || pc.transform == root) continue;
                            if (IsSameOrDescendant(pc.transform, slot.VisitBtn)) continue;
                            if (IsSameOrDescendant(pc.transform, slot.RemoveBtn)) continue;
                            // Skip talent pills (they carry TMP_Text or A1PopoverTrigger for talent tooltip).
                            if (pc.GetComponent<TMP_Text>() != null || pc.GetComponentInChildren<TMP_Text>(true) != null)
                            {
                                // Details icon button has no non-empty text (or only tooltip popover); skip buttons with talent names.
                                TMP_Text inner = pc.GetComponentInChildren<TMP_Text>(true);
                                if (inner != null && !string.IsNullOrEmpty(inner.text) &&
                                    inner.text.Trim() != "详情" && inner.text.Trim() != "詳情")
                                {
                                    continue;
                                }
                            }
                            slot.DetailsBtn = pc.gameObject;
                            break;
                        }
                    }
                }
                catch { }
            }

            if (Plugin.EnableDebugLayoutLog != null && Plugin.EnableDebugLayoutLog.Value && Plugin.LogSource != null)
            {
                Plugin.LogSource.LogInfo(string.Format("AllyCard buttons resolved: details='{0}', visit='{1}', remove='{2}'",
                    slot.DetailsBtn != null ? slot.DetailsBtn.name : "null",
                    slot.VisitBtn != null ? slot.VisitBtn.name : "null",
                    slot.RemoveBtn != null ? slot.RemoveBtn.name : "null"));
            }
        }

        private static GameObject FindButtonRootForChild(Transform child, Transform cardRoot)
        {
            Transform cur = child;
            GameObject best = null;
            while (cur != null && cur != cardRoot)
            {
                if (cur.GetComponent<A1PointerClick>() != null)
                {
                    best = cur.gameObject;
                    // If parent is an ActionButton wrapper holding only this button frame, prefer the wrapper so hiding removes borders too.
                    if (cur.parent != null && cur.parent != cardRoot &&
                        (cur.name == "Frame" || cur.name == "__ComponentInstance" || cur.parent.name.IndexOf("remove", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        best = cur.parent.gameObject;
                    }
                    break;
                }
                cur = cur.parent;
            }
            return best != null ? best : child.gameObject;
        }

        private static bool IsSameOrDescendant(Transform target, GameObject ancestor)
        {
            if (target == null || ancestor == null) return false;
            Transform anc = ancestor.transform;
            Transform cur = target;
            while (cur != null)
            {
                if (cur == anc) return true;
                cur = cur.parent;
            }
            return false;
        }

        private void RebindCardButtonClicks(CardSlot slot)
        {
            if (slot == null) return;
            CardSlot capturedSlot = slot;

            BindA1Click(slot.DetailsBtn, delegate { OnCardDetailFor(capturedSlot.BoundItem); });
            BindA1Click(slot.VisitBtn, delegate { OnCardVisitFor(capturedSlot.BoundItem); });
            BindA1Click(slot.RemoveBtn, delegate { OnCardRemoveFor(capturedSlot.BoundItem); });
        }

        private static void BindA1Click(GameObject buttonRoot, Action callback)
        {
            if (buttonRoot == null || callback == null) return;
            try
            {
                Il2CppSystem.Action il2cppAction = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(callback);
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<A1PointerClick> clicks =
                    buttonRoot.GetComponentsInChildren<A1PointerClick>(true);
                if (clicks != null && clicks.Length > 0)
                {
                    for (int i = 0; i < clicks.Length; i++)
                    {
                        A1PointerClick pc = clicks[i];
                        if (pc == null) continue;
                        pc.OnClick = il2cppAction;
                        pc.EnsureRaycastTarget();
                    }
                    return;
                }

                // Fallback: add A1PointerClick if buttonRoot did not expose one in children.
                A1PointerClick added = buttonRoot.AddComponent<A1PointerClick>();
                added.OnClick = il2cppAction;
                added.EnsureRaycastTarget();
            }
            catch { }
        }

        private void RebindCardPortals(GameObject cardGo)
        {
            if (cardGo == null || _portalHostRt == null) return;
            try
            {
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<A1Portal> portals =
                    cardGo.GetComponentsInChildren<A1Portal>(true);
                if (portals != null)
                {
                    for (int i = 0; i < portals.Length; i++)
                    {
                        A1Portal portal = portals[i];
                        if (portal == null) continue;
                        portal.localHost = _portalHostRt;
                        portal.LocalHost = _portalHostRt;
                    }
                }

                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<A1PopoverTrigger> triggers =
                    cardGo.GetComponentsInChildren<A1PopoverTrigger>(true);
                if (triggers != null)
                {
                    for (int i = 0; i < triggers.Length; i++)
                    {
                        A1PopoverTrigger trig = triggers[i];
                        if (trig == null) continue;
                        if (trig.Portal != null)
                        {
                            trig.Portal.localHost = _portalHostRt;
                            trig.Portal.LocalHost = _portalHostRt;
                        }
                    }
                }
            }
            catch { }
        }

        private void CloseActiveCardPortals()
        {
            for (int i = 0; i < _cardPool.Count; i++)
            {
                CardSlot slot = _cardPool[i];
                if (slot == null || slot.Go == null) continue;
                try
                {
                    Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<A1Portal> portals =
                        slot.Go.GetComponentsInChildren<A1Portal>(true);
                    if (portals != null)
                    {
                        for (int p = 0; p < portals.Length; p++)
                        {
                            if (portals[p] != null) portals[p].UnmountNow();
                        }
                    }
                }
                catch { }
            }
        }

        private static GameObject FindChildByName(Transform root, string targetName)
        {
            if (root == null) return null;
            Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<Transform> children =
                root.GetComponentsInChildren<Transform>(true);
            if (children == null) return null;
            for (int i = 0; i < children.Length; i++)
            {
                Transform t = children[i];
                if (t != null && t != root && string.Equals(t.name, targetName, StringComparison.OrdinalIgnoreCase))
                    return t.gameObject;
            }
            return null;
        }

        // --- Card Actions ---

        private void OnCardDetailRequested()
        {
            if (_commandHost != null) OnCardDetailFor(_commandHost.Selected);
        }

        private void OnCardVisitRequested()
        {
            if (_commandHost != null) OnCardVisitFor(_commandHost.Selected);
        }

        private void OnCardRemoveRequested()
        {
            if (_commandHost != null) OnCardRemoveFor(_commandHost.Selected);
        }

        private void OnCardDetailFor(DaoAllyItem item)
        {
            if (item == null) return;
            TbNpcBaseCfgId npcId = item.Id;
            try
            {
                CloseActiveCardPortals();
                Il2CppSystem.Collections.Generic.List<TbNpcBaseCfgId> navIds =
                    new Il2CppSystem.Collections.Generic.List<TbNpcBaseCfgId>();
                for (int i = 0; i < _lastResultIds.Count; i++)
                {
                    navIds.Add(_lastResultIds[i]);
                }
                if (navIds.Count == 0) navIds.Add(npcId);

                Plugin.ActiveDetailSessionIds = navIds;

                UIManager.Instance.ShowPanelById(
                    PanelId.NpcDetailPanel,
                    DelegateSupport.ConvertDelegate<Il2CppSystem.Action<BaseUI>>((Action<BaseUI>)delegate(BaseUI ui)
                    {
                        NpcDetailPanel detailPanel = ui != null ? ui.TryCast<NpcDetailPanel>() : null;
                        if (detailPanel == null)
                        {
                            Plugin.ActiveDetailSessionIds = null;
                            return;
                        }
                        detailPanel.SetDaoAllyData(npcId);
                    }),
                    false,
                    null,
                    null);
            }
            catch (Exception ex)
            {
                Plugin.ActiveDetailSessionIds = null;
                if (Plugin.LogSource != null) Plugin.LogSource.LogError("OnCardDetailFor failed: " + ex);
            }
        }

        private void OnCardVisitFor(DaoAllyItem item)
        {
            if (item == null) return;
            TbNpcBaseCfgId npcId = item.Id;
            try
            {
                CloseActiveCardPortals();
                GameWorldModel world = NpcTalentIndex.GetCurrentWorld();
                NpcModel npc = world != null ? world.GetNpc(npcId, true) : null;
                if (npc != null && npc.IsWorldActive && npc.CurrentSpace != null && npc.CurrentSpace.IsWorldActive)
                {
                    string locationName = NpcDaoAllyPresentation.ResolveVisitLocation(npc.CurrentSpace);
                    QuestTrackingTarget target = new QuestTrackingTarget(TrackingTargetType.Npc, npcId.Value);
                    TrackingTargetNavigationResult res = TrackingTargetNavigator.Navigate(target, locationName);
                    if (res != TrackingTargetNavigationResult.Failed)
                    {
                        return;
                    }
                }

                string unavailable = "暫無可追蹤位置";
                try
                {
                    if (ConfigManager.T != null && ConfigManager.T.TbStrConfig != null)
                        unavailable = Il2CppSafe.GetL10nValue(ConfigManager.T.TbStrConfig.NPC_DAO_ALLY_TRACE_UNAVAILABLE);
                }
                catch { }
                if (MessageTipManager.Instance != null)
                    MessageTipManager.Instance.ShowTipRaw(unavailable, MsgTipSource.Default);
            }
            catch (Exception ex)
            {
                if (Plugin.LogSource != null) Plugin.LogSource.LogError("OnCardVisitFor failed: " + ex);
            }
        }

        private void OnCardRemoveFor(DaoAllyItem item)
        {
            if (item == null) return;
            TbNpcBaseCfgId npcId = item.Id;
            try
            {
                CloseActiveCardPortals();
                NpcRelationManager relMgr = NpcRelationManager.Instance;
                if (relMgr == null || !relMgr.IsDaoAlly(npcId)) return;

                CommonConfirmViewModel confirmVm = NpcDaoAllyPresentation.CreateRemoveConfirmation(item.Name);
                if (confirmVm == null) return;
                confirmVm.add_ConfirmRequested(DelegateSupport.ConvertDelegate<Il2CppSystem.Action>((Action)delegate
                {
                    NpcDaoAllyFailure failure;
                    if (relMgr.TryRemoveDaoAlly(npcId, out failure))
                    {
                        RefreshSearchResults(false);
                    }
                    else
                    {
                        NpcDaoAllyPresentation.ShowFailure(failure);
                    }
                }));
                CommonConfirm.Show(confirmVm);
            }
            catch (Exception ex)
            {
                if (Plugin.LogSource != null) Plugin.LogSource.LogError("OnCardRemoveFor failed: " + ex);
            }
        }

        private void OnPanelCloseRequested()
        {
            try
            {
                PausePanel.ClosePausePanel();
            }
            catch { }
        }

        private sealed class CardSlot
        {
            public GameObject CellGo;
            public GameObject Go;
            public RectTransform Rt;
            public UPFViewBase View;
            public DaoAllyItem BoundItem;
            public bool ButtonsResolved;
            public GameObject DetailsBtn;
            public GameObject VisitBtn;
            public GameObject RemoveBtn;
        }
    }
}
