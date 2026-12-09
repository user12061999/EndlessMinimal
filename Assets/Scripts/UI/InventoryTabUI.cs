using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Equipment;
using BerserkIdle.Stats;
using BerserkIdle.Save;

namespace BerserkIdle.UI
{
    /// <summary>
    /// Displays owned items and allows one-click visual and stat equipping.
    /// </summary>
    public class InventoryTabUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform _itemsContainer;
        [SerializeField] private ItemCardUI _itemCardPrefab;
        [SerializeField] private EquipmentDatabaseSO _database;
        [SerializeField] private ScrollRect _scrollRect;
        [SerializeField] private Button _filterButton;

        private readonly List<ItemCardUI> _spawnedCards = new List<ItemCardUI>();
        private StatManager _subscribedStats;
        private float _lastCellWidth = -1f;
        private int _slotFilter = -1;
        private int _rarityFilter = -1;
        private Button _qualityFilterButton;
        private EquipmentDetailsUI _detailsPopup;
        private EquipmentLoadoutsUI _loadoutsPopup;
        private Button _loadoutsButton;
        private TMP_InputField _searchInput;
        private Button _resetButton;
        private TextMeshProUGUI _searchSummary, _emptyState;
        private string[] _searchTerms = System.Array.Empty<string>();
        public Button LoadoutsButton => _loadoutsButton;
        public TMP_InputField SearchInput => _searchInput;
        public Button ResetButton => _resetButton;
        public int VisibleItemCount { get; private set; }

        private void Awake()
        {
            EnsureRuntimeScroll();
        }

        private void OnEnable()
        {
            EnsureRuntimeScroll();
            RefreshInventory();
        }

        private void Start()
        {
            _subscribedStats = StatManager.Instance;
            if (_subscribedStats != null)
            {
                _subscribedStats.OnStatsRecalculated += RefreshInventory;
            }
            RefreshInventory();
        }

        private void OnDestroy()
        {
            if (_detailsPopup != null) Destroy(_detailsPopup.gameObject);
            if (_loadoutsPopup != null) Destroy(_loadoutsPopup.gameObject);
            if (_subscribedStats != null)
            {
                _subscribedStats.OnStatsRecalculated -= RefreshInventory;
            }
        }

        private void OnDisable()
        {
            if (_detailsPopup != null) _detailsPopup.Close();
            if (_loadoutsPopup != null) _loadoutsPopup.Close();
        }

        private void Update()
        {
            if (_scrollRect == null || _scrollRect.viewport == null || _itemsContainer == null) return;
            GridLayoutGroup grid = _itemsContainer.GetComponent<GridLayoutGroup>();
            if (grid == null) return;

            float availableWidth = _scrollRect.viewport.rect.width - grid.padding.horizontal;
            if (availableWidth < 1f || Mathf.Abs(availableWidth - _lastCellWidth) < 1f) return;

            grid.cellSize = new Vector2(availableWidth, grid.cellSize.y);
            _lastCellWidth = availableWidth;
        }

        private void EnsureRuntimeScroll()
        {
            if (_itemsContainer == null) return;

            GridLayoutGroup grid = _itemsContainer.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                grid.startAxis = GridLayoutGroup.Axis.Vertical;
                grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
                grid.childAlignment = TextAnchor.UpperCenter;
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 1;
                grid.padding = new RectOffset(18, 18, 192, 16);
                grid.spacing = new Vector2(0f, 14f);
                grid.cellSize = new Vector2(grid.cellSize.x, 242f);

                RectTransform contentRect = _itemsContainer as RectTransform;
                if (contentRect != null)
                {
                    contentRect.anchorMin = new Vector2(0f, 1f);
                    contentRect.anchorMax = new Vector2(1f, 1f);
                    contentRect.pivot = new Vector2(0.5f, 1f);
                    contentRect.anchoredPosition = Vector2.zero;
                    contentRect.sizeDelta = new Vector2(0f, 0f);
                }

                ContentSizeFitter fitter = _itemsContainer.GetComponent<ContentSizeFitter>();
                if (fitter == null) fitter = _itemsContainer.gameObject.AddComponent<ContentSizeFitter>();
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            RectMask2D mask = GetComponent<RectMask2D>();
            if (mask == null) mask = gameObject.AddComponent<RectMask2D>();

            bool addedScrollRect = false;
            if (_scrollRect == null) _scrollRect = GetComponent<ScrollRect>();
            if (_scrollRect == null)
            {
                _scrollRect = gameObject.AddComponent<ScrollRect>();
                _scrollRect.enabled = false;
                addedScrollRect = true;
            }
            _scrollRect.content = _itemsContainer as RectTransform;
            _scrollRect.viewport = transform as RectTransform;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 34f;

            RectTransform viewport = transform as RectTransform;
            RectTransform trackRect = null;
            foreach (Transform child in transform)
                if (child.name == "InventoryScrollbar")
                    trackRect = child as RectTransform;

            if (trackRect == null)
            {
                var trackObject = new GameObject("InventoryScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
                trackObject.layer = gameObject.layer;
                trackObject.transform.SetParent(transform, false);
                trackRect = trackObject.GetComponent<RectTransform>();
                trackRect.anchorMin = new Vector2(1f, 0f);
                trackRect.anchorMax = new Vector2(1f, 1f);
                trackRect.pivot = new Vector2(1f, 0.5f);
                trackRect.anchoredPosition = new Vector2(-8f, 0f);
                trackRect.sizeDelta = new Vector2(10f, -20f);

                Image trackImage = trackObject.GetComponent<Image>();
                trackImage.color = new Color(0.06f, 0.06f, 0.08f, 0.38f);

                var handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
                handleObject.layer = gameObject.layer;
                handleObject.transform.SetParent(trackRect, false);
                RectTransform handleRect = handleObject.GetComponent<RectTransform>();
                handleRect.anchorMin = Vector2.zero;
                handleRect.anchorMax = Vector2.one;
                handleRect.sizeDelta = new Vector2(-4f, -4f);
                handleRect.anchoredPosition = Vector2.zero;
                Image handleImage = handleObject.GetComponent<Image>();
                handleImage.color = new Color(0.88f, 0.81f, 0.67f, 0.88f);

                Scrollbar bar = trackObject.GetComponent<Scrollbar>();
                bar.enabled = false;
                bar.handleRect = handleRect;
                bar.targetGraphic = handleImage;
                bar.direction = Scrollbar.Direction.TopToBottom;
                bar.size = 0.22f;
                _scrollRect.verticalScrollbar = bar;
                _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                bar.enabled = true;
                addedScrollRect = true;
            }
            else
            {
                Scrollbar existingBar = trackRect.GetComponent<Scrollbar>();
                if (existingBar != null && _scrollRect.verticalScrollbar != existingBar)
                {
                    _scrollRect.verticalScrollbar = existingBar;
                    _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
                    addedScrollRect = true;
                }
            }

            if (addedScrollRect) _scrollRect.enabled = true;

            if (viewport != null) LayoutRebuilder.MarkLayoutForRebuild(viewport);
            EnsureFilterButton();
        }

        private void EnsureFilterButton()
        {
            if (_filterButton == null)
            {
                var filterTransform = transform.Find("InventoryEquipmentFilter");
                if (filterTransform == null)
                {
                    var go = new GameObject("InventoryEquipmentFilter", typeof(RectTransform), typeof(Image), typeof(Button));
                    go.layer = gameObject.layer;
                    go.transform.SetParent(transform, false);
                    var rect = go.GetComponent<RectTransform>();
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                    rect.pivot = new Vector2(0.5f, 1f);
                    rect.anchoredPosition = new Vector2(0f, -10f);
                    rect.sizeDelta = new Vector2(440f, 64f);
                    filterTransform = go.transform;

                    var sourceImage = _itemCardPrefab != null ? _itemCardPrefab.GetComponentInChildren<Button>()?.GetComponent<Image>() : null;
                    var image = go.GetComponent<Image>();
                    if (sourceImage != null)
                    {
                        image.sprite = sourceImage.sprite;
                        image.type = sourceImage.type;
                    }
                    image.color = new Color(0.2f, 0.55f, 0.86f, 1f);
                    var button = go.GetComponent<Button>();
                    button.targetGraphic = image;

                    var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                    labelObject.transform.SetParent(go.transform, false);
                    var labelRect = labelObject.GetComponent<RectTransform>();
                    labelRect.anchorMin = Vector2.zero;
                    labelRect.anchorMax = Vector2.one;
                    labelRect.sizeDelta = new Vector2(-12f, -8f);
                    var label = labelObject.GetComponent<TextMeshProUGUI>();
                    label.font = TMP_Settings.defaultFontAsset;
                    label.color = Color.white;
                    label.alignment = TextAlignmentOptions.Center;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 16f;
                    label.fontSizeMax = 24f;
                    label.raycastTarget = false;
                }
                _filterButton = filterTransform.GetComponent<Button>();
            }

            if (_filterButton != null)
            {
                var rect = _filterButton.transform as RectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.185f, 1f);
                rect.sizeDelta = new Vector2(320, 64);
                _filterButton.onClick.RemoveListener(CycleSlotFilter);
                _filterButton.onClick.AddListener(CycleSlotFilter);
                _filterButton.transform.SetAsLastSibling();
                RefreshFilterLabel();
            }
            EnsureQualityFilter();
            EnsureLoadoutsButton();
            EnsureSearchControls();
            CasualUI.Apply(transform);
        }

        private void EnsureSearchControls()
        {
            if (_searchInput != null || _filterButton == null) return;
            var toolbar = new GameObject("InventoryToolbar", typeof(RectTransform), typeof(Image));
            toolbar.layer = gameObject.layer;
            toolbar.transform.SetParent(transform, false);
            toolbar.transform.SetSiblingIndex(_itemsContainer.GetSiblingIndex() + 1);
            var toolbarRect = (RectTransform)toolbar.transform;
            toolbarRect.anchorMin = new Vector2(0, 1);
            toolbarRect.anchorMax = Vector2.one;
            toolbarRect.offsetMin = new Vector2(0, -186);
            toolbarRect.offsetMax = Vector2.zero;
            toolbar.GetComponent<Image>().color = new Color(0.16f, 0.19f, 0.24f);
            var field = new GameObject("InventorySearch", typeof(RectTransform), typeof(Image));
            field.layer = gameObject.layer;
            field.SetActive(false);
            field.transform.SetParent(transform, false);
            var rect = (RectTransform)field.transform;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(18, -146);
            rect.offsetMax = new Vector2(-200, -86);
            var background = field.GetComponent<Image>();
            background.color = new Color(0.07f, 0.10f, 0.16f);
            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.layer = gameObject.layer;
            textArea.transform.SetParent(field.transform, false);
            var textRect = (RectTransform)textArea.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12, 7);
            textRect.offsetMax = new Vector2(-12, -7);
            var text = SearchLabel("Text", textArea.transform);
            text.enableAutoSizing = false;
            text.fontSize = 24;
            text.enableWordWrapping = false;
            var placeholder = SearchLabel("Placeholder", textArea.transform);
            placeholder.text = "Search name, category or quality...";
            placeholder.color = new Color(0.65f, 0.70f, 0.78f);
            _searchInput = field.AddComponent<TMP_InputField>();
            _searchInput.targetGraphic = background;
            _searchInput.textViewport = textRect;
            _searchInput.textComponent = text;
            _searchInput.placeholder = placeholder;
            _searchInput.characterLimit = EquipmentSearch.MaxQueryLength;
            _searchInput.lineType = TMP_InputField.LineType.SingleLine;
            _searchInput.richText = false;
            _searchInput.restoreOriginalTextOnEscape = false;
            _searchInput.customCaretColor = true;
            _searchInput.caretColor = Color.white;
            _searchInput.navigation = new Navigation { mode = Navigation.Mode.None };
            _searchInput.onValueChanged.AddListener(SearchChanged);
            field.SetActive(true);
            _resetButton = Instantiate(_filterButton, transform);
            _resetButton.name = "InventoryResetFilters";
            _resetButton.onClick.RemoveAllListeners();
            _resetButton.onClick.AddListener(ResetFilters);
            _resetButton.navigation = new Navigation { mode = Navigation.Mode.None };
            var resetRect = (RectTransform)_resetButton.transform;
            resetRect.anchorMin = resetRect.anchorMax = Vector2.one;
            resetRect.pivot = Vector2.one;
            resetRect.anchoredPosition = new Vector2(-26, -86);
            resetRect.sizeDelta = new Vector2(160, 60);
            _resetButton.GetComponentInChildren<TextMeshProUGUI>().text = "RESET";
            _searchSummary = SearchLabel("InventorySearchSummary", transform);
            _searchSummary.rectTransform.anchorMin = new Vector2(0, 1);
            _searchSummary.rectTransform.anchorMax = Vector2.one;
            _searchSummary.rectTransform.offsetMin = new Vector2(18, -180);
            _searchSummary.rectTransform.offsetMax = new Vector2(-30, -150);
            _searchSummary.fontSizeMax = 20;
            _emptyState = SearchLabel("InventoryEmptyState", transform);
            _emptyState.rectTransform.anchorMin = new Vector2(0.05f, 1);
            _emptyState.rectTransform.anchorMax = new Vector2(0.95f, 1);
            _emptyState.rectTransform.offsetMin = new Vector2(0, -330);
            _emptyState.rectTransform.offsetMax = new Vector2(0, -210);
            _emptyState.alignment = TextAlignmentOptions.Center;
            _emptyState.gameObject.SetActive(false);
        }

        private TextMeshProUGUI SearchLabel(string name, Transform parent)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.gameObject.layer = gameObject.layer;
            label.transform.SetParent(parent, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = label.fontSizeMax = 24;
            label.fontSizeMin = 16;
            label.enableAutoSizing = true;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = Color.white;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }

        private void SearchChanged(string query)
        {
            _searchTerms = EquipmentSearch.Terms(query);
            RefreshInventory();
            ScrollToTop();
        }

        public void ResetFilters()
        {
            _slotFilter = _rarityFilter = -1;
            _searchTerms = System.Array.Empty<string>();
            if (_searchInput != null) _searchInput.SetTextWithoutNotify("");
            RefreshFilterLabel();
            RefreshQualityLabel();
            RefreshInventory();
            ScrollToTop();
        }

        private void ScrollToTop()
        {
            if (_scrollRect == null) return;
            _scrollRect.StopMovement();
            if (_itemsContainer is RectTransform content) LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            _scrollRect.verticalNormalizedPosition = 1f;
        }

        private void EnsureQualityFilter()
        {
            if (_qualityFilterButton != null || _filterButton == null) return;
            var control = new GameObject("InventoryQualityFilter", typeof(RectTransform), typeof(Image), typeof(Button));
            control.layer = gameObject.layer;
            control.transform.SetParent(transform, false);
            var rect = control.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.555f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0, -10);
            rect.sizeDelta = new Vector2(320, 64);
            var image = control.GetComponent<Image>();
            var source = _filterButton.GetComponent<Image>();
            image.sprite = source.sprite;
            image.type = source.type;
            image.color = new Color(0.3f, 0.4f, 0.55f);
            _qualityFilterButton = control.GetComponent<Button>();
            _qualityFilterButton.targetGraphic = image;
            _qualityFilterButton.navigation = new Navigation { mode = Navigation.Mode.None };
            _qualityFilterButton.onClick.AddListener(CycleQualityFilter);
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.layer = gameObject.layer;
            labelObject.transform.SetParent(control.transform, false);
            var label = labelObject.GetComponent<TextMeshProUGUI>();
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(6, 4);
            label.rectTransform.offsetMax = new Vector2(-6, -4);
            label.font = TMP_Settings.defaultFontAsset;
            label.fontSizeMin = 16;
            label.fontSizeMax = 24;
            label.enableAutoSizing = true;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            RefreshQualityLabel();
        }

        private void CycleQualityFilter()
        {
            _rarityFilter++;
            if (_rarityFilter >= WeaponQuality.Count) _rarityFilter = -1;
            RefreshQualityLabel();
            RefreshInventory();
            ScrollToTop();
        }

        private void RefreshQualityLabel()
        {
            if (_qualityFilterButton == null) return;
            _qualityFilterButton.GetComponentInChildren<TextMeshProUGUI>().text = _rarityFilter < 0
                ? "ALL QUALITIES" : ((Rarity)_rarityFilter).ToString().ToUpperInvariant();
        }

        private void CycleSlotFilter()
        {
            _slotFilter = _slotFilter < 0 ? 0 : _slotFilter + 1;
            if (_slotFilter >= 5) _slotFilter = -1;
            RefreshFilterLabel();
            RefreshInventory();
            ScrollToTop();
        }

        private void RefreshFilterLabel()
        {
            if (_filterButton == null) return;
            var label = _filterButton.GetComponentInChildren<TextMeshProUGUI>();
            if (label == null) return;
            string[] names = { "WEAPONS", "HEADGEAR", "ARMOR", "SHIELDS", "MOUNTS" };
            label.text = _slotFilter < 0 ? "ALL EQUIPMENT" : names[_slotFilter];
        }

        public void SetDatabase(EquipmentDatabaseSO db) => _database = db;

        public void RefreshInventory()
        {
            if (!isActiveAndEnabled) return;
            var sm = StatManager.Instance;
            if (sm == null || _database == null || _itemsContainer == null || _itemCardPrefab == null) return;

            // Keep slots in a predictable order and put equipped items first in each slot.
            var owned = sm.OwnedItems
                .Select(entry => new { Item = _database.GetItemById(entry.Key), Count = entry.Value })
                .Where(entry => entry.Item != null && entry.Count > 0)
                .ToArray();
            int cardIndex = 0;
            foreach (var entry in owned
                .Where(entry => _slotFilter < 0 || entry.Item.slot == (EquipmentSlot)_slotFilter)
                .Where(entry => _rarityFilter < 0 || entry.Item.rarity == (Rarity)_rarityFilter)
                .Where(entry => EquipmentSearch.Matches(entry.Item, _searchTerms))
                .OrderBy(entry => entry.Item.slot)
                .ThenByDescending(entry => IsEquipped(sm, entry.Item))
                .ThenByDescending(entry => entry.Item.rarity)
                .ThenBy(entry => entry.Item.itemId, System.StringComparer.Ordinal))
            {
                if (cardIndex == _spawnedCards.Count) _spawnedCards.Add(Instantiate(_itemCardPrefab, _itemsContainer));
                else if (_spawnedCards[cardIndex] == null) _spawnedCards[cardIndex] = Instantiate(_itemCardPrefab, _itemsContainer);
                var card = _spawnedCards[cardIndex++];
                card.Setup(entry.Item, entry.Count, IsEquipped(sm, entry.Item), OnEquipItem, ShowItemDetails);
                card.gameObject.SetActive(true);
            }
            for (int i = cardIndex; i < _spawnedCards.Count; i++)
                if (_spawnedCards[i] != null) _spawnedCards[i].gameObject.SetActive(false);
            VisibleItemCount = cardIndex;
            if (_searchSummary != null)
                _searchSummary.text = $"SHOWING {cardIndex:N0} / {owned.Length:N0} OWNED · Filters and search combine";
            if (_emptyState != null)
            {
                _emptyState.gameObject.SetActive(cardIndex == 0);
                _emptyState.text = owned.Length == 0 ? "NO EQUIPMENT YET\nSummon equipment to grow your collection."
                    : "NO EQUIPMENT MATCHES\nTry another search or press RESET to show all owned items.";
            }
        }

        private void OnEquipItem(EquipmentDataSO item)
        {
            if (StatManager.Instance == null || item == null) return;

            StatManager stats = StatManager.Instance;
            if (stats.EquippedItems.TryGetValue(item.slot, out EquipmentDataSO equipped)
                && equipped != null && equipped.itemId == item.itemId)
                stats.UnequipItem(item.slot);
            else
                stats.EquipItem(item);
            SaveSystem.Instance.SaveGame();
        }

        public void ShowItemDetails(EquipmentDataSO item)
        {
            if (item == null || !isActiveAndEnabled || StatManager.Instance.GetOwnedEquipment(item.itemId) == null) return;
            if (_loadoutsPopup != null) _loadoutsPopup.Close();
            if (_detailsPopup == null)
            {
                var canvas = GetComponentInParent<Canvas>().rootCanvas;
                var popup = new GameObject("EquipmentDetailsPopup", typeof(RectTransform));
                popup.layer = gameObject.layer;
                popup.SetActive(false);
                popup.transform.SetParent(canvas.transform, false);
                var rect = popup.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                _detailsPopup = popup.AddComponent<EquipmentDetailsUI>();
                _detailsPopup.Build(TMP_Settings.defaultFontAsset, _itemCardPrefab.GetComponentInChildren<Button>().GetComponent<Image>().sprite);
            }
            _detailsPopup.Show(item.itemId);
        }

        private void EnsureLoadoutsButton()
        {
            if (_loadoutsButton != null || _filterButton == null) return;
            _loadoutsButton = Instantiate(_filterButton, transform);
            _loadoutsButton.name = "InventoryLoadouts";
            _loadoutsButton.onClick.RemoveAllListeners();
            _loadoutsButton.onClick.AddListener(ShowLoadouts);
            _loadoutsButton.navigation = new Navigation { mode = Navigation.Mode.None };
            var rect = (RectTransform)_loadoutsButton.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.865f, 1f);
            rect.anchoredPosition = new Vector2(0, -10);
            rect.sizeDelta = new Vector2(220, 64);
            _loadoutsButton.GetComponentInChildren<TextMeshProUGUI>().text = "GEAR SETS";
        }

        public void ShowLoadouts()
        {
            if (!isActiveAndEnabled) return;
            if (_detailsPopup != null) _detailsPopup.Close();
            if (_loadoutsPopup == null)
            {
                var popup = new GameObject("EquipmentLoadoutsPopup", typeof(RectTransform));
                popup.layer = gameObject.layer;
                popup.SetActive(false);
                popup.transform.SetParent(GetComponentInParent<Canvas>().rootCanvas.transform, false);
                var rect = (RectTransform)popup.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                _loadoutsPopup = popup.AddComponent<EquipmentLoadoutsUI>();
                _loadoutsPopup.Build(TMP_Settings.defaultFontAsset, _filterButton.GetComponent<Image>().sprite);
            }
            _loadoutsPopup.Show();
        }

        private static bool IsEquipped(StatManager stats, EquipmentDataSO item) => item != null
            && stats.EquippedItems.TryGetValue(item.slot, out EquipmentDataSO equipped)
            && equipped != null && equipped.itemId == item.itemId;
    }
}
