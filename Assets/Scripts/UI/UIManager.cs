using System;
using UnityEngine;
using UnityEngine.UI;

namespace BerserkIdle.UI
{
    public enum NavTab
    {
        Training,
        Inventory,
        Gacha
    }

    /// <summary>
    /// Master UI manager controlling Bottom Navigation Bar tabs and dialog popups.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public const int HudSortingOrder = 2000;

        private static UIManager _instance;
        public static UIManager Instance
        {
            get
            {
                if (_instance == null) _instance = FindObjectOfType<UIManager>();
                return _instance;
            }
        }

        [Header("Panels")]
        [SerializeField] private GameObject _trainingPanel;
        [SerializeField] private GameObject _inventoryPanel;
        [SerializeField] private GameObject _gachaPanel;

        [Header("Tab Buttons")]
        [SerializeField] private Button _tabTrainingBtn;
        [SerializeField] private Button _tabInventoryBtn;
        [SerializeField] private Button _tabGachaBtn;

        [Header("Tab Sprites")]
        [SerializeField] private Sprite _activeTabSprite;
        [SerializeField] private Sprite _inactiveTabSprite;

        private NavTab _currentTab = NavTab.Training;

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(gameObject);

            var canvas = GetComponent<Canvas>();
            if (canvas != null) canvas.sortingOrder = Mathf.Max(canvas.sortingOrder, HudSortingOrder);

            if (_tabTrainingBtn != null) _tabTrainingBtn.onClick.AddListener(() => SwitchTab(NavTab.Training));
            if (_tabInventoryBtn != null) _tabInventoryBtn.onClick.AddListener(() => SwitchTab(NavTab.Inventory));
            if (_tabGachaBtn != null) _tabGachaBtn.onClick.AddListener(() => SwitchTab(NavTab.Gacha));
        }

        private void Start()
        {
            SwitchTab(NavTab.Training);
        }

        public void SwitchTab(NavTab tab)
        {
            _currentTab = tab;

            if (_trainingPanel != null) _trainingPanel.SetActive(tab == NavTab.Training);
            if (_inventoryPanel != null) _inventoryPanel.SetActive(tab == NavTab.Inventory);
            if (_gachaPanel != null) _gachaPanel.SetActive(tab == NavTab.Gacha);

            UpdateTabButtonVisual(_tabTrainingBtn, tab == NavTab.Training);
            UpdateTabButtonVisual(_tabInventoryBtn, tab == NavTab.Inventory);
            UpdateTabButtonVisual(_tabGachaBtn, tab == NavTab.Gacha);
        }

        private void UpdateTabButtonVisual(Button btn, bool isActive)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                if (_activeTabSprite != null && _inactiveTabSprite != null)
                {
                    img.sprite = isActive ? _activeTabSprite : _inactiveTabSprite;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                }
                else
                {
                    img.color = isActive ? new Color(1f, 0.85f, 0.4f) : new Color(0.6f, 0.6f, 0.6f);
                }
            }
        }
    }
}
