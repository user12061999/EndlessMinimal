using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Equipment;
using BerserkIdle.Stats;

namespace BerserkIdle.UI
{
    public class GachaTabUI : MonoBehaviour
    {
        [Header("Buttons")]
        [SerializeField] private Button _pull1Btn;
        [SerializeField] private Button _pull10Btn;
        [SerializeField] private TextMeshProUGUI _pull1CostText;
        [SerializeField] private TextMeshProUGUI _pull10CostText;

        [Header("Results Dialog")]
        [SerializeField] private GameObject _resultPanel;
        [SerializeField] private Transform _resultContainer;
        [SerializeField] private ItemCardUI _resultCardPrefab;
        [SerializeField] private Button _closeResultBtn;
        [SerializeField] private Button _backdropCloseBtn;
        [SerializeField] private Button _claimCollectionBtn;

        private readonly List<ItemCardUI> _spawnedResultCards = new List<ItemCardUI>();
        private StatManager _subscribedStats;
        private ScrollRect _resultsScroll;
        private GridLayoutGroup _resultsGrid;
        private float _lastResultWidth = -1f;

        private void Awake()
        {
            EnsureCollectionAction();
            EnsureResultLayout();
            SetupListeners();
        }

        private void EnsureCollectionAction()
        {
            if (_claimCollectionBtn != null || _pull10Btn == null) return;
            var sourceButton = _pull10Btn;
            var sourceImage = sourceButton.GetComponent<Image>();
            var sourceText = sourceButton.GetComponentInChildren<TextMeshProUGUI>();
            var copy = new GameObject("ClaimEquipmentCollection", typeof(RectTransform), typeof(Image), typeof(Button));
            copy.layer = sourceButton.gameObject.layer;
            copy.transform.SetParent(transform, false);
            var rect = copy.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.62f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(720f, 76f);
            var image = copy.GetComponent<Image>();
            if (sourceImage != null)
            {
                image.sprite = sourceImage.sprite;
                image.type = sourceImage.type;
            }
            image.color = new Color(0.3f, 0.74f, 0.38f, 1f);
            image.raycastTarget = true;
            _claimCollectionBtn = copy.GetComponent<Button>();
            _claimCollectionBtn.targetGraphic = image;
            _claimCollectionBtn.colors = sourceButton.colors;
            _claimCollectionBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.layer = copy.layer;
            labelObject.transform.SetParent(copy.transform, false);
            var labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.sizeDelta = new Vector2(-14f, -8f);
            var label = labelObject.GetComponent<TextMeshProUGUI>();
            if (sourceText != null) label.font = sourceText.font;
            label.text = "CLAIM ALL EQUIPMENT";
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = 26f;
            label.raycastTarget = false;
        }

        private void LateUpdate() => RefreshResultLayout();

        private void OnRectTransformDimensionsChange() => RefreshResultLayout();

        public void RefreshResultLayout()
        {
            if (_resultPanel == null || !_resultPanel.activeInHierarchy || _resultsScroll == null || _resultsGrid == null) return;
            float width = _resultsScroll.viewport.rect.width;
            if (width < 1f || Mathf.Abs(width - _lastResultWidth) < 1f) return;
            _resultsGrid.cellSize = new Vector2(Mathf.Max(1f,
                (width - _resultsGrid.padding.horizontal - _resultsGrid.spacing.x) * 0.5f), 240f);
            _lastResultWidth = width;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_resultsScroll.content);
        }

        private void EnsureResultLayout()
        {
            if (_resultPanel == null || _resultContainer == null) return;

            var resultRect = _resultPanel.transform as RectTransform;
            resultRect.anchorMin = Vector2.zero;
            resultRect.anchorMax = Vector2.one;
            resultRect.offsetMin = resultRect.offsetMax = Vector2.zero;

            Transform dialogTransform = _resultPanel.transform.Find("Card");
            RectTransform dialog = dialogTransform as RectTransform;
            if (dialog == null)
            {
                dialog = new GameObject("Card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                dialog.gameObject.layer = _resultPanel.layer;
                dialog.SetParent(_resultPanel.transform, false);
            }
            dialog.anchorMin = new Vector2(0.05f, 0.15f);
            dialog.anchorMax = new Vector2(0.95f, 0.85f);
            dialog.offsetMin = dialog.offsetMax = Vector2.zero;

            var dialogImage = dialog.GetComponent<Image>();
            if (dialogImage == null) dialogImage = dialog.gameObject.AddComponent<Image>();
            CasualUI.ModalSurface(dialogImage);

            var backdrop = _resultPanel.GetComponent<Image>();
            if (backdrop != null)
            {
                backdrop.sprite = null;
                backdrop.type = Image.Type.Simple;
                backdrop.color = new Color(0.012f, 0.025f, 0.05f, 0.78f);
                backdrop.raycastTarget = true;
            }
            var backdropButton = _resultPanel.GetComponent<Button>();
            if (backdropButton != null)
            {
                backdropButton.targetGraphic = backdrop;
                backdropButton.transition = Selectable.Transition.None;
                backdropButton.navigation = new Navigation { mode = Navigation.Mode.None };
            }

            var existingChildren = new Transform[_resultPanel.transform.childCount - 1];
            int childIndex = 0;
            for (int i = 0; i < _resultPanel.transform.childCount; i++)
            {
                Transform child = _resultPanel.transform.GetChild(i);
                if (child != dialog) existingChildren[childIndex++] = child;
            }
            foreach (var child in existingChildren)
                if (child != null) child.SetParent(dialog, false);
            dialog.SetAsFirstSibling();

            Transform titleTransform = dialog.Find("Title");
            var title = titleTransform != null ? titleTransform.GetComponent<TextMeshProUGUI>() : null;
            if (title != null)
            {
                SetDialogArea(title.rectTransform, new Vector2(0.06f, 0.86f), new Vector2(0.94f, 0.97f));
                title.enableAutoSizing = true;
                title.fontSizeMin = 24f;
                title.fontSizeMax = 40f;
                title.alignment = TextAlignmentOptions.Center;
                title.raycastTarget = false;
            }
            if (_closeResultBtn != null)
                SetDialogArea(_closeResultBtn.transform as RectTransform, new Vector2(0.1f, 0.06f), new Vector2(0.9f, 0.15f));

            Transform viewportTransform = dialog.Find("ResultsViewport");
            if (viewportTransform == null)
            {
                var viewportObject = new GameObject("ResultsViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
                viewportObject.layer = _resultPanel.layer;
                viewportObject.transform.SetParent(dialog, false);
                viewportObject.GetComponent<Image>().color = Color.clear;
                viewportTransform = viewportObject.transform;
            }
            var viewport = viewportTransform as RectTransform;
            SetDialogArea(viewport, new Vector2(0.06f, 0.21f), new Vector2(0.94f, 0.82f));
            _resultsScroll = viewport.GetComponent<ScrollRect>();
            if (_resultsScroll == null) _resultsScroll = viewport.gameObject.AddComponent<ScrollRect>();

            if (_resultContainer.parent != viewport) _resultContainer.SetParent(viewport, false);
            var content = _resultContainer as RectTransform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            _resultsGrid = content.GetComponent<GridLayoutGroup>();
            if (_resultsGrid != null)
            {
                _resultsGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                _resultsGrid.constraintCount = 2;
                _resultsGrid.startAxis = GridLayoutGroup.Axis.Horizontal;
                _resultsGrid.childAlignment = TextAnchor.UpperCenter;
                _resultsGrid.padding = new RectOffset(8, 8, 8, 8);
                _resultsGrid.spacing = new Vector2(16f, 16f);
            }
            var fitter = content.GetComponent<ContentSizeFitter>();
            if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _resultsScroll.content = content;
            _resultsScroll.viewport = viewport;
            _resultsScroll.horizontal = false;
            _resultsScroll.vertical = true;
            _resultsScroll.movementType = ScrollRect.MovementType.Clamped;
            _resultsScroll.scrollSensitivity = 34f;
            _lastResultWidth = -1f;
        }

        private static void SetDialogArea(RectTransform rect, Vector2 min, Vector2 max)
        {
            if (rect == null) return;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

        private void Start()
        {
            SetupListeners();

            if (_pull1CostText != null) _pull1CostText.text = "30 DIA";
            if (_pull10CostText != null) _pull10CostText.text = "270 DIA";

            if (_resultPanel != null) _resultPanel.SetActive(false);

            RefreshButtons();
            _subscribedStats = StatManager.Instance;
            if (_subscribedStats != null)
            {
                _subscribedStats.OnCurrenciesChanged += RefreshButtons;
            }
        }

        private void SetupListeners()
        {
            if (_pull1Btn != null)
            {
                _pull1Btn.onClick.RemoveAllListeners();
                _pull1Btn.onClick.AddListener(() => ExecutePull(1, 30));
            }

            if (_pull10Btn != null)
            {
                _pull10Btn.onClick.RemoveAllListeners();
                _pull10Btn.onClick.AddListener(() => ExecutePull(10, 270));
            }

            if (_closeResultBtn != null)
            {
                _closeResultBtn.onClick.RemoveAllListeners();
                _closeResultBtn.onClick.AddListener(OpenInventory);
                var closeLabel = _closeResultBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (closeLabel != null)
                {
                    closeLabel.text = "OPEN EQUIPMENT";
                    closeLabel.enableAutoSizing = true;
                    closeLabel.fontSizeMin = 20f;
                    closeLabel.fontSizeMax = 34f;
                    closeLabel.raycastTarget = false;
                    var rect = closeLabel.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new Vector2(-24f, -12f);
                }
            }

            if (_claimCollectionBtn != null)
            {
                _claimCollectionBtn.onClick.RemoveAllListeners();
                _claimCollectionBtn.onClick.AddListener(ClaimEquipmentCollection);
            }

            if (_backdropCloseBtn != null)
            {
                _backdropCloseBtn.onClick.RemoveAllListeners();
                _backdropCloseBtn.onClick.AddListener(CloseResultPanel);
            }
            else if (_resultPanel != null)
            {
                var btn = _resultPanel.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(CloseResultPanel);
                }
            }
        }

        private void OnDestroy()
        {
            if (_subscribedStats != null)
            {
                _subscribedStats.OnCurrenciesChanged -= RefreshButtons;
            }
        }

        private void OnEnable()
        {
            SetupListeners();
            RefreshButtons();
        }

        private void RefreshButtons()
        {
            var sm = StatManager.Instance;
            if (sm == null) return;

            if (_pull1Btn != null) _pull1Btn.interactable = sm.Diamonds >= 30;
            if (_pull10Btn != null) _pull10Btn.interactable = sm.Diamonds >= 270;
            if (_claimCollectionBtn != null)
            {
                bool allCollected = sm.Database != null && sm.OwnedItems.Count >= sm.Database.items.Count;
                _claimCollectionBtn.interactable = !allCollected;
                var label = _claimCollectionBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null) label.text = allCollected ? "COLLECTION COMPLETE" : "CLAIM ALL EQUIPMENT";
            }
        }

        private void ClaimEquipmentCollection()
        {
            var stats = StatManager.Instance;
            if (stats == null) return;
            if (stats.GrantEquipmentCollection() > 0) BerserkIdle.Save.SaveSystem.Instance.SaveGame();
            RefreshButtons();
            if (UIManager.Instance != null) UIManager.Instance.SwitchTab(NavTab.Inventory);
        }

        private void OpenInventory()
        {
            CloseResultPanel();
            if (UIManager.Instance != null) UIManager.Instance.SwitchTab(NavTab.Inventory);
        }

        private void ExecutePull(int count, int cost)
        {
            var sm = StatManager.Instance;
            if (sm == null) return;

            var pulled = sm.PullGacha(count, cost / count);
            if (pulled != null && pulled.Count > 0)
            {
                BerserkIdle.Save.SaveSystem.Instance.SaveGame();
                ShowResults(pulled);
            }
        }

        public void ShowResults(List<EquipmentDataSO> items)
        {
            if (_resultPanel == null || _resultContainer == null) return;

            // Make sure listeners are ready
            SetupListeners();

            // Clear previous cards
            for (int i = 0; i < _spawnedResultCards.Count; i++)
            {
                if (_spawnedResultCards[i] != null) Destroy(_spawnedResultCards[i].gameObject);
            }
            _spawnedResultCards.Clear();

            // Ensure Result Panel is ON TOP of everything on the Canvas
            _resultPanel.transform.SetAsLastSibling();
            _resultPanel.SetActive(true);
            if (_resultsScroll != null)
            {
                _resultsScroll.StopMovement();
                _resultsScroll.content.anchoredPosition = Vector2.zero;
            }

            if (_resultCardPrefab != null)
            {
                var groupedItems = items.Where(item => item != null)
                    .GroupBy(item => item.itemId)
                    .ToArray();
                for (int i = 0; i < groupedItems.Length; i++)
                {
                    var reward = groupedItems[i];
                    var card = Instantiate(_resultCardPrefab, _resultContainer);
                    card.gameObject.SetActive(true);
                    RectTransform cardRect = card.transform as RectTransform;
                    if (cardRect != null) cardRect.sizeDelta = new Vector2(300f, 165f);
                    card.Setup(reward.First(), reward.Count(), false, null);
                    _spawnedResultCards.Add(card);
                }
            }
            UIPanelMotion.Reveal(_resultPanel, true);
        }

        public void CloseResultPanel()
        {
            if (_resultPanel != null)
            {
                _resultPanel.SetActive(false);
            }
        }
    }
}
