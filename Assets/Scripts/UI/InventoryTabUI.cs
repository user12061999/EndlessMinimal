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
            if (_subscribedStats != null)
            {
                _subscribedStats.OnStatsRecalculated -= RefreshInventory;
            }
        }

        private void OnDisable()
        {
            if (_detailsPopup != null) _detailsPopup.Close();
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
                grid.padding = new RectOffset(18, 18, 92, 16);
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
                rect.anchorMin = rect.anchorMax = new Vector2(0.25f, 1f);
                _filterButton.onClick.RemoveListener(CycleSlotFilter);
                _filterButton.onClick.AddListener(CycleSlotFilter);
                _filterButton.transform.SetAsLastSibling();
                RefreshFilterLabel();
            }
            EnsureQualityFilter();
        }

        private void EnsureQualityFilter()
        {
            if (_qualityFilterButton != null || _filterButton == null) return;
            var control = new GameObject("InventoryQualityFilter", typeof(RectTransform), typeof(Image), typeof(Button));
            control.layer = gameObject.layer;
            control.transform.SetParent(transform, false);
            var rect = control.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.75f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0, -10);
            rect.sizeDelta = new Vector2(440, 64);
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
            if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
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
            int cardIndex = 0;
            foreach (var kvp in sm.OwnedItems
                .Where(entry => _slotFilter < 0 || _database.GetItemById(entry.Key)?.slot == (EquipmentSlot)_slotFilter)
                .Where(entry => _rarityFilter < 0 || _database.GetItemById(entry.Key)?.rarity == (Rarity)_rarityFilter)
                .OrderBy(entry => GetSortSlot(_database.GetItemById(entry.Key)))
                .ThenByDescending(entry => IsEquipped(sm, _database.GetItemById(entry.Key)))
                .ThenByDescending(entry => GetRarity(_database.GetItemById(entry.Key)))
                .ThenBy(entry => entry.Key, System.StringComparer.Ordinal))
            {
                string id = kvp.Key;
                int count = kvp.Value;
                var itemData = _database.GetItemById(id);
                if (itemData == null) continue;

                bool isEquipped = false;
                if (sm.EquippedItems.TryGetValue(itemData.slot, out var equippedItem))
                {
                    isEquipped = equippedItem != null && equippedItem.itemId == itemData.itemId;
                }

                if (cardIndex == _spawnedCards.Count) _spawnedCards.Add(Instantiate(_itemCardPrefab, _itemsContainer));
                else if (_spawnedCards[cardIndex] == null) _spawnedCards[cardIndex] = Instantiate(_itemCardPrefab, _itemsContainer);
                var card = _spawnedCards[cardIndex++];
                card.Setup(itemData, count, isEquipped, OnEquipItem, ShowItemDetails);
                card.gameObject.SetActive(true);
            }
            for (int i = cardIndex; i < _spawnedCards.Count; i++)
                if (_spawnedCards[i] != null) _spawnedCards[i].gameObject.SetActive(false);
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

        private static int GetSortSlot(EquipmentDataSO item) => item != null ? (int)item.slot : int.MaxValue;

        private static int GetRarity(EquipmentDataSO item) => item != null ? (int)item.rarity : int.MinValue;

        private static bool IsEquipped(StatManager stats, EquipmentDataSO item) => item != null
            && stats.EquippedItems.TryGetValue(item.slot, out EquipmentDataSO equipped)
            && equipped != null && equipped.itemId == item.itemId;
    }
}
