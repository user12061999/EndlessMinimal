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
        private int _observedImpacts;
        private Color _bossNameColor;
        private ButtonTone _autoButtonTone = ButtonTone.Disabled;
        private ButtonTone _challengeButtonTone = ButtonTone.Disabled;

        private void Start()
        {
            _stage = StageManager.Instance;
            _hero = FindObjectOfType<HeroController>();
            if (_bossNameText != null) _bossNameColor = _bossNameText.color;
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
                        ShowMessage(_trackedBoss.HeavyAttackName + "! Tap DODGE on Journey or use a stun to interrupt.", new Color(1f, 0.55f, 0.3f));
                    _windupShown = _trackedBoss.IsWindingUp;
                    if (_trackedBoss.InterruptCount > _observedInterrupts)
                    {
                        _observedInterrupts = _trackedBoss.InterruptCount;
                        ShowMessage("INTERRUPTED! Boss takes 35% more damage for 3s.", new Color(1f, 0.85f, 0.3f));
                    }
                    if (_trackedBoss.HeavyAttacksExecuted > _observedImpacts)
                    {
                        _observedImpacts = _trackedBoss.HeavyAttacksExecuted;
                        bool hit = _trackedBoss.LastHeavyAttackHitHero;
                        ShowMessage(hit ? _trackedBoss.HeavyAttackName + " HIT · Dodge earlier or interrupt the next warning."
                            : _trackedBoss.HasGroundHazard ? "SLAM MISSED · Stay clear of the ground effect or dispel it with a stun."
                            : "SLAM MISSED · The boss is recovering. Close in and strike!", hit ? new Color(1f, 0.55f, 0.3f) : CasualUI.Mint);
                    }
                    if (_trackedBoss.IsEnraged && !_enrageShown)
                    {
                        _enrageShown = true;
                        ShowMessage("BOSS ENRAGED! Attack speed +50% — finish it with skills!", new Color(1f, 0.45f, 0.25f));
                    }
                    if (_bossNameText != null)
                    {
                        _bossNameText.color = _trackedBoss.IsPerfectDodgeWindow ? CasualUI.Gold : _bossNameColor;
                        string identity = _trackedBoss.BossName + (_trackedBoss.Trait != BossTrait.None ? " · " + BossTraits.Name(_trackedBoss.Trait) : "");
                        _bossNameText.text = _trackedBoss.IsPerfectDodgeWindow ? $"{_trackedBoss.HeavyAttackName} {_trackedBoss.WindupRemaining:F1}s · PERFECT DODGE!"
                            : _trackedBoss.IsWindingUp ? $"{_trackedBoss.HeavyAttackName} {_trackedBoss.WindupRemaining:F1}s — TARGET LOCKED"
                            : _trackedBoss.HasGroundHazard ? identity + $" · {_trackedBoss.RegionalBoss.HazardName} {_trackedBoss.HazardRemaining:F1}s"
                            : _trackedBoss.VulnerabilityRemaining > 0f ? identity + $" · EXPOSED +{_trackedBoss.VulnerabilityBonus:P0}"
                            : _trackedBoss.SlamHealRemaining > 0f ? identity + " · BLOOD DRAIN"
                            : _trackedBoss.IsEnraged ? identity + " · ENRAGED!"
                            : _trackedBoss.IsGuarded ? identity + " · ARMORED" : identity;
                    }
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
                var stats = BerserkIdle.Stats.StatManager.Instance;
                bool milestone = _stage != null && BerserkIdle.Equipment.BossMilestoneLoot.IsMilestone(_stage.CurrentStage)
                    && _stage.CurrentStage > stats.HighestClearedStage;
                string loot = milestone ? " · " + BerserkIdle.Equipment.BossMilestoneLoot.Quality(_stage.CurrentStage).ToString().ToUpperInvariant() + " GEAR" : "";
                var trait = _stage != null ? BossTraits.AtStage(_stage.CurrentStage) : BossTrait.None;
                string preview = " · " + RegionalBosses.AtStage(_stage != null ? _stage.CurrentStage : 1).Name
                    + (trait != BossTrait.None ? " · " + BossTraits.Name(trait) : "");
                _waveProgressText.text = current >= target ? "BOSS READY" + preview + loot : $"MONSTERS: {current} / {target}" + preview + loot;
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
            _observedImpacts = 0;

            if (_waveProgressPanel != null) _waveProgressPanel.SetActive(false);
            if (_bossPanel != null) _bossPanel.SetActive(true);

            if (_bossNameText != null)
            {
                _bossNameText.color = _bossNameColor;
                _bossNameText.text = boss != null ? boss.BossName + (boss.Trait != BossTrait.None ? " · " + BossTraits.Name(boss.Trait) : "") : $"STAGE {stage} BOSS";
            }
            var trait = boss != null ? boss.Trait : BossTrait.None;
            ShowMessage((boss != null ? boss.BossName : $"STAGE {stage} BOSS") + " APPEARS!\n"
                + (boss != null && boss.RegionalBoss.HazardDuration > 0f ? boss.RegionalBoss.Hint
                    : trait != BossTrait.None ? BossTraits.Hint(trait) : RegionalBosses.AtStage(stage).Hint), new Color(1f, 0.75f, 0.25f));
            RefreshControls();
        }

        private void HandleBossFightEnded(int stage, bool isVictory)
        {
            _trackedBoss = null;

            if (_bossPanel != null) _bossPanel.SetActive(false);
            if (_waveProgressPanel != null) _waveProgressPanel.SetActive(true);
            if (isVictory)
                ShowMessage($"STAGE {stage} VICTORY! +{BigNumberFormatter.Format(_stage.LastVictoryGold)} GOLD  +{_stage.LastVictoryDiamonds} DIAMONDS"
                    + (_stage.LastVictoryLoot != null ? $"\nBONUS LOOT: {_stage.LastVictoryLoot.DisplayName}" : ""), new Color(0.45f, 1f, 0.6f));
            else
                ShowMessage(_stage.LastDefeatReason == "timeout" ? "TIME UP! Upgrade ATK and challenge the boss again."
                    : _stage.LastDefeatReason == "hero_death" ? "DEFEAT! Upgrade HP or equipment and try again."
                    : _stage.LastDefeatReason == "retreat" ? "RETREATED TO FARM · Train or change your party before retrying."
                    : "Boss not ready. Keep farming to prepare.", new Color(1f, 0.55f, 0.4f));
            RefreshControls();
        }

        private void HandleHeroDied()
        {
            if (_stage == null || _stage.State != StageState.BossFight)
                ShowMessage("RESPAWNING — upgrade HP to survive longer.", new Color(1f, 0.65f, 0.45f));
        }

        private void HandleEliteSpawned(EnemyController elite)
        {
            if (elite == null || _messageTimer > 0f) return;
            ShowMessage($"{elite.AffixName} ELITE: {elite.AffixDescription}\nRewards: x4 gold and +2 diamonds", new Color(0.65f, 0.9f, 1f));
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
            if (_stage == null) return;
            if (_stage.State == StageState.BossFight) _stage.TryRetreatFromBoss();
            else _stage.TryChallengeBoss();
        }

        private void RefreshControls()
        {
            if (_stage == null) return;
            bool dead = _hero != null && _hero.IsDead;
            if (_autoBossText != null)
                _autoBossText.text = _stage.AutoChallengeBoss ? "AUTO BOSS: ON" : "MODE: FARM";
            if (_autoBossBtn != null)
            {
                var tone = _stage.AutoChallengeBoss ? ButtonTone.Success : ButtonTone.Standard;
                if (_autoButtonTone != tone) { CasualUI.SetButtonTone(_autoBossBtn, tone); _autoButtonTone = tone; }
            }
            if (_challengeBossBtn != null)
                _challengeBossBtn.interactable = (_stage.IsBossReady || _stage.State == StageState.BossFight) && !dead;
            if (_challengeBossBtn != null)
            {
                var tone = dead ? ButtonTone.Disabled
                    : _stage.State == StageState.BossFight ? ButtonTone.Danger
                    : _stage.IsBossReady ? ButtonTone.Primary : ButtonTone.Disabled;
                if (_challengeButtonTone != tone) { CasualUI.SetButtonTone(_challengeBossBtn, tone); _challengeButtonTone = tone; }
            }
            if (_challengeBossText != null)
                _challengeBossText.text = dead ? $"RESPAWN: {_hero.RespawnRemaining:F1}s"
                    : _stage.State == StageState.BossFight ? "RETREAT TO FARM"
                    : _stage.IsBossReady ? "CHALLENGE BOSS" : $"PREPARING: {_stage.KillsInCurrentWave}/{_stage.KillsRequiredForBoss}";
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
