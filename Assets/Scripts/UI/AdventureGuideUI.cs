using TMPro;
using UnityEngine;
using UnityEngine.UI;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;

namespace BerserkIdle.UI
{
    /// <summary>A non-blocking objective strip that follows the current combat and journey state.</summary>
    public class AdventureGuideUI : MonoBehaviour
    {
        private TextMeshProUGUI _title, _description, _actionLabel;
        private Button _action;
        private StatManager _stats;
        private StageManager _stage;
        private HeroController _hero;
        private float _refreshTimer;
        private RectTransform _timingTrack;
        private Image _timingFill, _perfectZone;
        private TextMeshProUGUI _timingLabel;
        private ButtonTone _actionTone = ButtonTone.Disabled;
        private enum GuideAction { None, Training, Equipment, Summon, Party, Goals, Claim, Challenge, Resume, AutoSkills, ViewLoot, Dodge, SkillTraining, Loadouts, Interrupt, Dispel }
        private GuideAction _currentAction;
        private int _interruptSlot = -1;
        private SkillDataSO _interruptSkill;
        private EnemyController _actionBoss;
        private uint _actionBossVersion;
        private int _actionStartingImpacts, _actionStartingInterrupts;
        public Button ActionButton => _action;
        public string Title => _title != null ? _title.text : "";

        public void Build(TMP_FontAsset font, Sprite buttonSprite)
        {
            if (_title != null) return;
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(0.055f, 0);
            rect.anchorMax = new Vector2(0.945f, 0);
            rect.sizeDelta = new Vector2(0, 108);
            // Keep the guide above fixed-height bottom controls even in short editor Game views.
            rect.anchoredPosition = new Vector2(0, 941);
            var background = gameObject.AddComponent<Image>();
            background.color = new Color(0.065f, 0.10f, 0.16f, 0.92f);
            background.raycastTarget = false;
            _title = Label("JourneyTitle", font, 0.02f, 0.53f, 0.75f, 0.94f, 25);
            _title.color = new Color(1f, 0.85f, 0.4f);
            _description = Label("JourneyDescription", font, 0.02f, 0.08f, 0.75f, 0.51f, 21);
            _description.enableWordWrapping = true;
            var action = Area("JourneyAction", 0.77f, 0.15f, 0.98f, 0.85f);
            var image = action.gameObject.AddComponent<Image>();
            image.sprite = buttonSprite;
            image.type = Image.Type.Sliced;
            image.color = new Color(0.25f, 0.5f, 0.72f);
            _action = action.gameObject.AddComponent<Button>();
            _action.targetGraphic = image;
            _action.navigation = new Navigation { mode = Navigation.Mode.None };
            _action.onClick.AddListener(Act);
            _actionLabel = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _actionLabel.gameObject.layer = gameObject.layer;
            _actionLabel.transform.SetParent(action, false);
            _actionLabel.rectTransform.anchorMin = Vector2.zero;
            _actionLabel.rectTransform.anchorMax = Vector2.one;
            _actionLabel.rectTransform.offsetMin = new Vector2(5, 5);
            _actionLabel.rectTransform.offsetMax = new Vector2(-5, -5);
            _actionLabel.font = font;
            _actionLabel.fontSize = 23;
            _actionLabel.fontSizeMin = 15;
            _actionLabel.fontSizeMax = 23;
            _actionLabel.enableAutoSizing = true;
            _actionLabel.alignment = TextAlignmentOptions.Center;
            _actionLabel.raycastTarget = false;
            _timingTrack = Area("SlamTiming", 0.02f, 0.025f, 0.75f, 0.26f);
            var timingBackground = _timingTrack.gameObject.AddComponent<Image>();
            timingBackground.color = CasualUI.Navy;
            timingBackground.raycastTarget = false;
            _timingFill = TimingImage("Elapsed", _timingTrack, new Color(0.75f, 0.18f, 0.12f));
            _perfectZone = TimingImage("PerfectWindow", _timingTrack, new Color(1f, 0.82f, 0.3f, 0.45f));
            _perfectZone.rectTransform.anchorMax = new Vector2(1, 0.38f);
            _timingLabel = Label("SlamTimingLabel", font, 0, 0, 1, 1, 17);
            _timingLabel.rectTransform.SetParent(_timingTrack, false);
            _timingLabel.rectTransform.anchorMin = new Vector2(0, 0.22f);
            _timingLabel.rectTransform.offsetMin = new Vector2(4, 0);
            _timingLabel.rectTransform.offsetMax = new Vector2(-4, 0);
            _timingLabel.alignment = TextAlignmentOptions.Center;
            _timingTrack.gameObject.SetActive(false);
            CasualUI.Apply(transform);
        }

        private void Start()
        {
            _stats = StatManager.Instance;
            _stage = StageManager.Instance;
            _hero = FindObjectOfType<HeroController>();
            Refresh();
        }

        private void Update()
        {
            _refreshTimer -= Time.unscaledDeltaTime;
            bool charging = _stage != null && _stage.CurrentBoss != null && _stage.CurrentBoss.IsWindingUp;
            if (_refreshTimer > 0 && !charging) return;
            _refreshTimer = 0.2f;
            Refresh();
        }

        public void Refresh()
        {
            if (_stats == null || _stage == null || _title == null) return;
            RefreshTiming();
            _interruptSlot = -1;
            _interruptSkill = null;
            _actionBoss = null;
            if (_hero != null && _hero.IsDead)
            {
                Show("RECOVERING", $"Respawn in {_hero.RespawnRemaining:F1}s. Training HP improves survival.", "TRAIN HP", GuideAction.Training);
                return;
            }
            if (_stage.State == StageState.BossFight)
            {
                var boss = _stage.CurrentBoss;
                bool charging = boss != null && boss.IsWindingUp;
                var skills = SkillManager.Instance;
                bool manual = skills != null && !skills.AutoCast;
                if (charging && _hero != null && _hero.IsDodging)
                {
                    Show("DODGING " + boss.HeavyAttackName, "Holding outside the warning until impact. Combat resumes automatically.", "DODGING", GuideAction.None);
                    return;
                }
                if (charging && _hero != null && _hero.CanDodge)
                {
                    RememberBossAction(boss);
                    Show(boss.HeavyAttackName + (boss.IsPerfectDodgeWindow ? " · PERFECT DODGE NOW" : " · DODGE NOW"),
                        boss.IsPerfectDodgeWindow ? "Escape before impact for a +100% sword counter. A late dodge can still be hit."
                            : "Dodge for a +50% counter, or time the final 0.5s for +100%. Stuns interrupt.",
                        boss.IsPerfectDodgeWindow ? "PERFECT\nDODGE" : "DODGE", GuideAction.Dodge);
                    return;
                }
                if (charging)
                {
                    bool outside = _hero != null && Mathf.Abs(_hero.transform.position.x - boss.HeavyAttackCenter.x) > EnemyController.HeavyAttackRadius;
                    if (outside)
                        Show("OUTSIDE " + boss.HeavyAttackName, "You are outside the locked impact area. Keep clear until the warning ends.", "SAFE", GuideAction.None);
                    else if (skills != null && (_interruptSlot = skills.GetReadyBossInterruptSlot()) >= 0)
                    {
                        _interruptSkill = skills.EquippedSkills[_interruptSlot];
                        RememberBossAction(boss);
                        Show("DODGE RECOVERING · INTERRUPT NOW", _interruptSkill.skillName + " stops Slam and exposes the boss for +35% damage.",
                            "INTERRUPT", GuideAction.Interrupt);
                    }
                    else
                        Show(boss.HeavyAttackName + " · DEFENSE RECOVERING", "No stun ready in range. Watch skill cooldowns and stay clear of the warning.",
                            _hero != null && _hero.DodgeRemaining > 0f ? $"DODGE\n{_hero.DodgeRemaining:F1}s" : "NOT READY", GuideAction.None);
                    return;
                }
                bool hasTrait = boss != null && boss.Trait != BossTrait.None;
                if (boss != null && boss.HasGroundHazard)
                {
                    bool inside = _hero != null && boss.IsInsideGroundHazard(_hero.transform.position);
                    if (inside && skills != null && (_interruptSlot = skills.GetReadyGroundDispelSlot()) >= 0)
                    {
                        _interruptSkill = skills.EquippedSkills[_interruptSlot];
                        RememberBossAction(boss);
                        Show(boss.RegionalBoss.HazardName + " · CLEAR GROUND", _interruptSkill.skillName
                            + " stuns the boss and removes the ground effect.", "CLEAR\nGROUND", GuideAction.Dispel);
                        return;
                    }
                    Show(boss.RegionalBoss.HazardName + $" · {boss.HazardRemaining:F1}s", inside ? boss.RegionalBoss.Hint
                        : "Holding clear of the ground effect. Skills can still hit; combat resumes when safe.",
                        inside ? "USE STUN" : "SAFE", GuideAction.None);
                    return;
                }
                var combat = _hero != null ? _hero.GetComponent<HeroCombat>() : null;
                if (!charging && combat != null && combat.CounterattackRemaining > 0f)
                {
                    bool perfect = combat.IsPerfectCounterattack;
                    Show(perfect ? "PERFECT DODGE · COUNTER +100%" : "DODGE SUCCESS · COUNTER READY",
                        $"Next sword hit: +{(perfect ? 100 : 50)}% damage · {combat.CounterattackRemaining:F1}s left. Close in to strike.",
                        manual ? "AUTO SKILLS" : "COUNTER READY", manual ? GuideAction.AutoSkills : GuideAction.None);
                    return;
                }
                Show(charging ? "BOSS IS CHARGING" : hasTrait ? "BOSS FIGHT · " + BossTraits.Name(boss.Trait) : "BOSS FIGHT", charging
                    ? "Use Thunder Strike or Berserk Roar to interrupt; stay outside the red area."
                    : hasTrait && boss.Trait == BossTrait.Bulwark && boss.GuardBreakRemaining > 0f
                    ? $"GUARD BROKEN · {boss.GuardBreakRemaining:F1}s. Use damage skills before its armor returns."
                    : hasTrait ? BossTraits.Hint(boss.Trait)
                    : boss != null && boss.RegionalBoss.HazardDuration > 0f ? boss.RegionalBoss.Hint
                    : $"Win within {_stage.BossTimeRemaining:F1}s, or retreat to prepare your build.",
                    manual ? "AUTO SKILLS" : "FIGHTING", manual ? GuideAction.AutoSkills : GuideAction.None);
                return;
            }
            if (_stats.PendingBossLoot != null)
            {
                Show($"STAGE {_stats.PendingBossLootStage} · BONUS EQUIPMENT", _stats.PendingBossLoot.DisplayName
                    + " · Added to your collection. Inspect before equipping.", "VIEW LOOT", GuideAction.ViewLoot);
                return;
            }
            if (_stats.CanClaimAdventure)
            {
                GoalReward reward = AdventurePath.Reward(_stats.AdventureClaims);
                Show($"JOURNEY {_stats.AdventureClaims + 1}/{AdventurePath.Count} COMPLETE",
                    $"{AdventurePath.Title(_stats.AdventureClaims)} · +{BigNumberFormatter.Format(reward.Gold)} gold / +{reward.Diamonds} diamonds", "CLAIM", GuideAction.Claim);
                return;
            }
            if (_stage.Recovery.IsActive)
            {
                bool improved = _stage.Recovery.HasImproved(_stats);
                bool attack = _stage.Recovery.reason == "timeout";
                Show(improved ? "READY TO TRY AGAIN" : attack ? "TIME UP · PREPARE YOUR ATTACK" : "DEFEAT · BUILD YOUR DEFENSE",
                    improved ? "Your build is stronger. Resume Auto Boss when ready."
                        : attack ? "Train ATK or enhance your weapon; aim for +10% ATK."
                        : "Train HP or enhance your armor; aim for +10% HP.",
                    improved ? "RESUME" : attack ? "TRAIN ATK" : "TRAIN HP", improved ? GuideAction.Resume : GuideAction.Training);
                return;
            }
            if (_stats.ClaimableGoalCount > 0)
            {
                Show("EXPEDITION REWARD READY", "Claim goal rewards to fund your next upgrades.", "GOALS", GuideAction.Goals);
                return;
            }
            if (_stage.IsBossReady && !_stage.AutoChallengeBoss)
            {
                var trait = BossTraits.AtStage(_stage.CurrentStage);
                Show(trait == BossTrait.None ? "BOSS READY · FARM MODE" : "BOSS READY · " + BossTraits.Name(trait),
                    trait == BossTrait.None ? "Challenge once, or resume automatic stage progression." : BossTraits.Hint(trait), "CHALLENGE", GuideAction.Challenge);
                return;
            }
            int step = _stats.AdventureClaims;
            if (AdventurePath.IsValid(step))
            {
                var destination = AdventurePath.Destination(step);
                GuideAction action = destination == AdventureDestination.Training ? GuideAction.Training
                    : destination == AdventureDestination.Party ? GuideAction.Party : destination == AdventureDestination.Summon ? GuideAction.Summon
                    : destination == AdventureDestination.Equipment ? GuideAction.Equipment
                    : destination == AdventureDestination.SkillTraining ? GuideAction.SkillTraining : destination == AdventureDestination.Loadouts ? GuideAction.Loadouts
                    : !_stage.AutoChallengeBoss ? GuideAction.Resume : GuideAction.None;
                string label = action == GuideAction.Training ? "TRAINING" : action == GuideAction.Party ? "PARTY"
                    : action == GuideAction.Summon ? "SUMMON" : action == GuideAction.Equipment ? "EQUIPMENT"
                    : action == GuideAction.SkillTraining ? "TRAIN SKILLS" : action == GuideAction.Loadouts ? "GEAR SETS"
                    : action == GuideAction.Resume ? "AUTO BOSS" : "IN PROGRESS";
                Show($"JOURNEY {step + 1}/{AdventurePath.Count} · {AdventurePath.Title(step)}",
                    $"{Mathf.Min(AdventurePath.Progress(_stats, step), AdventurePath.Target(step))}/{AdventurePath.Target(step)} · {AdventurePath.Instruction(step)}", label, action);
                return;
            }
            long boundary = ((long)_stage.CurrentStage - 1) / ExpeditionRegions.StagesPerRegion * ExpeditionRegions.StagesPerRegion + 1 + ExpeditionRegions.StagesPerRegion;
            Show("JOURNEY COMPLETE · KEEP EXPLORING", $"Next region: stage {boundary:N0} · Next bonus gear: boss {BerserkIdle.Equipment.BossMilestoneLoot.NextStage(_stats.HighestClearedStage):N0}.", "TRAINING", GuideAction.Training);
        }

        private void Show(string title, string description, string label, GuideAction action)
        {
            _title.text = title;
            _description.text = description;
            _actionLabel.text = label;
            _currentAction = action;
            _action.interactable = action != GuideAction.None;
            var tone = action == GuideAction.None ? ButtonTone.Disabled
                : action == GuideAction.Claim || action == GuideAction.Interrupt || action == GuideAction.Dispel || (action == GuideAction.Dodge && _stage.CurrentBoss.IsPerfectDodgeWindow)
                ? ButtonTone.Primary : ButtonTone.Standard;
            if (_actionTone != tone) { CasualUI.SetButtonTone(_action, tone); _actionTone = tone; }
        }

        private void RefreshTiming()
        {
            var boss = _stage.State == StageState.BossFight ? _stage.CurrentBoss : null;
            bool visible = boss != null && boss.IsWindingUp && (_hero == null || !_hero.IsDead);
            _timingTrack.gameObject.SetActive(visible);
            _title.rectTransform.anchorMin = new Vector2(0.02f, visible ? 0.64f : 0.53f);
            _description.rectTransform.anchorMin = new Vector2(0.02f, visible ? 0.28f : 0.08f);
            _description.rectTransform.anchorMax = new Vector2(0.75f, visible ? 0.62f : 0.51f);
            if (!visible) return;
            float duration = Mathf.Max(0.01f, boss.ActiveWindupDuration);
            float elapsed = 1f - Mathf.Clamp01(boss.WindupRemaining / duration);
            _timingFill.rectTransform.anchorMax = new Vector2(elapsed, 0.38f);
            _timingFill.color = boss.IsPerfectDodgeWindow ? CasualUI.Gold : new Color(0.75f, 0.18f, 0.12f);
            _perfectZone.rectTransform.anchorMin = new Vector2(1f - Mathf.Clamp01(HeroController.PerfectDodgeWindow / duration), 0);
            _timingLabel.text = boss.IsPerfectDodgeWindow ? $"PERFECT WINDOW · {boss.WindupRemaining:F1}s"
                : $"{boss.HeavyAttackName} {boss.WindupRemaining:F1}s · GOLD = PERFECT";
        }

        private Image TimingImage(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = gameObject.layer;
            image.transform.SetParent(parent, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void RememberBossAction(EnemyController boss)
        {
            _actionBoss = boss;
            _actionBossVersion = boss.SpawnVersion;
            _actionStartingImpacts = boss.HeavyAttacksExecuted;
            _actionStartingInterrupts = boss.InterruptCount;
        }

        private void Act()
        {
            // Evaluate again so a boss spawn, death, or last-moment claim cannot use a stale action.
            var requested = _currentAction;
            int requestedSlot = _interruptSlot;
            var requestedSkill = _interruptSkill;
            var requestedBoss = _actionBoss;
            uint requestedVersion = _actionBossVersion;
            int requestedImpacts = _actionStartingImpacts, requestedInterrupts = _actionStartingInterrupts;
            Refresh();
            var action = _currentAction;
            if (requested != action) return;
            if ((action == GuideAction.Dodge || action == GuideAction.Interrupt || action == GuideAction.Dispel)
                && (requestedBoss != _actionBoss || requestedVersion != _actionBossVersion
                    || requestedImpacts != _actionStartingImpacts || requestedInterrupts != _actionStartingInterrupts)) return;
            if (action == GuideAction.Dodge && _hero != null) _hero.TryDodge();
            else if (action == GuideAction.Interrupt || action == GuideAction.Dispel)
            {
                if (requestedSlot != _interruptSlot || requestedSkill != _interruptSkill) return;
                if (action == GuideAction.Dispel) SkillManager.Instance.TryDispelBossGround(_interruptSlot);
                else SkillManager.Instance.TryInterruptBoss(_interruptSlot);
            }
            else if (action == GuideAction.SkillTraining || action == GuideAction.Loadouts) AdventureNavigation.Follow(_stats.AdventureClaims);
            else if (action == GuideAction.ViewLoot && UIManager.Instance != null)
            {
                var item = _stats.PendingBossLoot;
                UIManager.Instance.SwitchTab(NavTab.Inventory);
                var inventory = FindObjectOfType<InventoryTabUI>();
                if (inventory != null && item != null)
                {
                    inventory.ShowItemDetails(item);
                    _stats.AcknowledgeBossLoot();
                    SaveSystem.Instance.SaveGame();
                }
            }
            else if (action == GuideAction.Claim)
            {
                if (_stats.TryClaimAdventure()) SaveSystem.Instance.SaveGame();
            }
            else if (action == GuideAction.Resume)
            {
                _stage.SetAutoChallengeBoss(true);
                SaveSystem.Instance.SaveGame();
            }
            else if (action == GuideAction.Challenge) _stage.TryChallengeBoss();
            else if (action == GuideAction.AutoSkills && SkillManager.Instance != null)
            {
                SkillManager.Instance.SetAutoCast(true);
                SaveSystem.Instance.SaveGame();
            }
            else if (UIManager.Instance != null && action != GuideAction.None)
                UIManager.Instance.SwitchTab(action == GuideAction.Equipment ? NavTab.Inventory : action == GuideAction.Summon
                    ? NavTab.Gacha : action == GuideAction.Party ? NavTab.Party : action == GuideAction.Goals ? NavTab.Goals : NavTab.Training);
            Refresh();
        }

        private RectTransform Area(string name, float minX, float minY, float maxX, float maxY)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = gameObject.layer;
            rect.SetParent(transform, false);
            rect.anchorMin = new Vector2(minX, minY);
            rect.anchorMax = new Vector2(maxX, maxY);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private TextMeshProUGUI Label(string name, TMP_FontAsset font, float minX, float minY, float maxX, float maxY, float size)
        {
            var text = Area(name, minX, minY, maxX, maxY).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.fontSizeMin = 16;
            text.fontSizeMax = size;
            text.enableAutoSizing = true;
            text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }
    }
}
