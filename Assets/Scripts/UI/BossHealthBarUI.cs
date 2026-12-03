using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BerserkIdle.Core;
using BerserkIdle.Combat;
using BerserkIdle.Save;

namespace BerserkIdle.UI
{
    /// <summary>
    /// Displays Boss Health Bar, countdown timer, and regular mob kill progress.
    /// </summary>
    public class BossHealthBarUI : MonoBehaviour
    {
        [Header("Boss Panel")]
        [SerializeField] private GameObject _bossPanel;
        [SerializeField] private TextMeshProUGUI _bossNameText;
        [SerializeField] private Slider _bossHpSlider;
        [SerializeField] private TextMeshProUGUI _bossHpText;
        [SerializeField] private TextMeshProUGUI _timerText;

        [Header("Wave Progress")]
        [SerializeField] private GameObject _waveProgressPanel;
        [SerializeField] private TextMeshProUGUI _waveProgressText;
        [SerializeField] private Slider _waveProgressBar;

        [Header("Encounter Controls")]
        [SerializeField] private Button _autoBossBtn;
        [SerializeField] private TextMeshProUGUI _autoBossText;
        [SerializeField] private Button _challengeBossBtn;
        [SerializeField] private TextMeshProUGUI _challengeBossText;
        [SerializeField] private TextMeshProUGUI _encounterText;

        private EnemyController _trackedBoss;
        private StageManager _stage;
        private HeroController _hero;
        private float _messageTimer;
        private float _controlRefreshTimer;
        private bool _enrageShown;
        private bool _windupShown;
        private int _observedInterrupts;

        private void Start()
        {
            _stage = StageManager.Instance;
            _hero = FindObjectOfType<HeroController>();
            var sm = _stage;
            if (sm != null)
            {
                sm.OnMobKillProgress += UpdateMobProgress;
                sm.OnBossSpawned += HandleBossSpawned;
                sm.OnBossFightEnded += HandleBossFightEnded;
                sm.OnAutoChallengeChanged += HandleAutoChallengeChanged;
                sm.OnEliteSpawned += HandleEliteSpawned;
                sm.OnStageChanged += HandleStageChanged;
                UpdateMobProgress(sm.KillsInCurrentWave, sm.KillsRequiredForBoss);
            }

            if (_autoBossBtn != null) _autoBossBtn.onClick.AddListener(ToggleAutoChallenge);
            if (_challengeBossBtn != null) _challengeBossBtn.onClick.AddListener(ChallengeBoss);
            if (_hero != null) _hero.OnDied += HandleHeroDied;
            if (sm != null && sm.State == StageState.BossFight) HandleBossSpawned(sm.CurrentStage, sm.CurrentBoss);
            else
            {
                if (_bossPanel != null) _bossPanel.SetActive(false);
                if (_waveProgressPanel != null) _waveProgressPanel.SetActive(true);
            }
            if (_encounterText != null) _encounterText.text = "";
            RefreshControls();
        }

        private void OnDestroy()
        {
            var sm = _stage;
            if (sm != null)
            {
                sm.OnMobKillProgress -= UpdateMobProgress;
                sm.OnBossSpawned -= HandleBossSpawned;
                sm.OnBossFightEnded -= HandleBossFightEnded;
                sm.OnAutoChallengeChanged -= HandleAutoChallengeChanged;
                sm.OnEliteSpawned -= HandleEliteSpawned;
                sm.OnStageChanged -= HandleStageChanged;
            }
            if (_hero != null) _hero.OnDied -= HandleHeroDied;
        }

        private void Update()
        {
            _controlRefreshTimer -= Time.unscaledDeltaTime;
            if (_controlRefreshTimer <= 0f)
            {
                _controlRefreshTimer = 0.1f;
                RefreshControls();
            }
            if (_messageTimer > 0f)
            {
                _messageTimer -= Time.unscaledDeltaTime;
                if (_messageTimer <= 0f && _encounterText != null) _encounterText.text = "";
            }

            var sm = _stage;
            if (sm != null && sm.State == StageState.BossFight)
            {
                if (_timerText != null)
                {
                    _timerText.text = $"{sm.BossTimeRemaining:F1}s";
                }

                if (_trackedBoss != null && !_trackedBoss.IsDead)
                {
                    if (_trackedBoss.IsWindingUp && !_windupShown)
                        ShowMessage("ĐỊA CHẤN! Dùng Sấm Sét / Gầm Thét để ngắt chiêu.", new Color(1f, 0.55f, 0.3f));
                    _windupShown = _trackedBoss.IsWindingUp;
                    if (_trackedBoss.InterruptCount > _observedInterrupts)
                    {
                        _observedInterrupts = _trackedBoss.InterruptCount;
                        ShowMessage("PHÁ CHIÊU! Boss nhận thêm 35% sát thương trong 3 giây.", new Color(1f, 0.85f, 0.3f));
                    }
                    if (_trackedBoss.IsEnraged && !_enrageShown)
                    {
                        _enrageShown = true;
                        if (_bossNameText != null) _bossNameText.text = $"TRÙM ẢI {sm.CurrentStage} - CUỒNG NỘ!";
                        ShowMessage("BOSS CUỒNG NỘ! Tốc đánh tăng 50% — dùng kỹ năng để kết liễu!", new Color(1f, 0.45f, 0.25f));
                    }
                    if (_bossNameText != null)
                        _bossNameText.text = _trackedBoss.IsWindingUp ? $"ĐỊA CHẤN {_trackedBoss.WindupRemaining:F1}s — VỊ TRÍ ĐÃ KHÓA"
                            : _trackedBoss.VulnerabilityRemaining > 0f ? $"TRÙM ẢI {sm.CurrentStage} — SUY YẾU +{_trackedBoss.VulnerabilityBonus:P0}"
                            : _trackedBoss.IsEnraged ? $"TRÙM ẢI {sm.CurrentStage} — CUỒNG NỘ!" : $"TRÙM ẢI {sm.CurrentStage} — ĐẠI CHIẾN BINH";
                    if (_trackedBoss.MaxHp > 0 && _bossHpSlider != null)
                    {
                        _bossHpSlider.value = Mathf.Clamp01((float)(_trackedBoss.CurrentHp / _trackedBoss.MaxHp));
                    }
                    if (_bossHpText != null)
                    {
                        _bossHpText.text = $"{BigNumberFormatter.Format(_trackedBoss.CurrentHp)} / {BigNumberFormatter.Format(_trackedBoss.MaxHp)}";
                    }
                }
            }
        }

        private void UpdateMobProgress(int current, int target)
        {
            if (_waveProgressText != null)
            {
                _waveProgressText.text = current >= target ? "BOSS ĐÃ SẴN SÀNG — CÓ THỂ TIẾP TỤC FARM" : $"QUÁI THƯỜNG: {current} / {target}";
            }
            RefreshControls();
            if (_waveProgressBar != null && target > 0)
            {
                _waveProgressBar.value = Mathf.Clamp01((float)current / target);
            }
        }

        private void HandleBossSpawned(int stage, EnemyController boss)
        {
            _trackedBoss = boss;
            _enrageShown = false;
            _windupShown = false;
            _observedInterrupts = 0;

            if (_waveProgressPanel != null) _waveProgressPanel.SetActive(false);
            if (_bossPanel != null) _bossPanel.SetActive(true);

            if (_bossNameText != null)
            {
                _bossNameText.text = $"TRÙM ẢI {stage} - ĐẠI CHIẾN BINH";
            }
            ShowMessage($"TRÙM ẢI {stage} XUẤT HIỆN!", new Color(1f, 0.75f, 0.25f));
            RefreshControls();
        }

        private void HandleBossFightEnded(int stage, bool isVictory)
        {
            _trackedBoss = null;

            if (_bossPanel != null) _bossPanel.SetActive(false);
            if (_waveProgressPanel != null) _waveProgressPanel.SetActive(true);
            if (isVictory)
                ShowMessage($"THẮNG ẢI {stage}! +{BigNumberFormatter.Format(_stage.LastVictoryGold)} VÀNG  +{_stage.LastVictoryDiamonds} K.CƯƠNG", new Color(0.45f, 1f, 0.6f));
            else
                ShowMessage(_stage.LastDefeatReason == "timeout" ? "HẾT GIỜ! Nâng ATK rồi thử lại boss."
                    : _stage.LastDefeatReason == "hero_death" ? "THẤT BẠI! Nâng HP hoặc trang bị rồi thử lại."
                    : "Chưa thể gọi boss. Tiếp tục farm để chuẩn bị.", new Color(1f, 0.55f, 0.4f));
            RefreshControls();
        }

        private void HandleHeroDied()
        {
            if (_stage == null || _stage.State != StageState.BossFight)
                ShowMessage("ĐANG HỒI SINH — nâng HP để trụ lâu hơn.", new Color(1f, 0.65f, 0.45f));
        }

        private void HandleEliteSpawned(EnemyController elite)
        {
            if (elite == null || _messageTimer > 0f) return;
            ShowMessage($"TINH ANH {elite.AffixName}: {elite.AffixDescription}\nThưởng x4 vàng và +2 kim cương", new Color(0.65f, 0.9f, 1f));
        }

        private void HandleStageChanged(int stage)
        {
            if (_stage == null || _stage.State == StageState.BossFight) return;
            bool abandonedBoss = _trackedBoss != null;
            _trackedBoss = null;
            if (_bossPanel != null) _bossPanel.SetActive(false);
            if (_waveProgressPanel != null) _waveProgressPanel.SetActive(true);
            if (abandonedBoss)
            {
                _messageTimer = 0f;
                if (_encounterText != null) _encounterText.text = "";
            }
            RefreshControls();
        }

        private void HandleAutoChallengeChanged(bool enabled) => RefreshControls();

        private void ToggleAutoChallenge()
        {
            if (_stage == null) return;
            _stage.SetAutoChallengeBoss(!_stage.AutoChallengeBoss);
            SaveSystem.Instance.SaveGame();
        }

        private void ChallengeBoss()
        {
            if (_stage != null) _stage.TryChallengeBoss();
        }

        private void RefreshControls()
        {
            if (_stage == null) return;
            bool dead = _hero != null && _hero.IsDead;
            if (_autoBossText != null)
                _autoBossText.text = _stage.AutoChallengeBoss ? "AUTO BOSS: BẬT" : "CHẾ ĐỘ: FARM";
            if (_challengeBossBtn != null)
                _challengeBossBtn.interactable = _stage.IsBossReady && !dead;
            if (_challengeBossText != null)
                _challengeBossText.text = dead ? $"HỒI SINH: {_hero.RespawnRemaining:F1}s"
                    : _stage.State == StageState.BossFight ? "ĐANG ĐÁNH BOSS"
                    : _stage.IsBossReady ? "ĐÁNH BOSS" : $"CHUẨN BỊ: {_stage.KillsInCurrentWave}/{_stage.KillsRequiredForBoss}";
        }

        private void ShowMessage(string message, Color color)
        {
            _messageTimer = 7f;
            if (_encounterText == null) return;
            _encounterText.text = message;
            _encounterText.color = color;
        }
    }
}
