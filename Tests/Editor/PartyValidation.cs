using System;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Editor;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Stats;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PartyValidation
{
    private static int _assertions;
    private static StatManager _stats;
    private static StageManager _stage;
    private static EnemyManager _enemies;
    private static HeroController _hero;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _enemies = new GameObject("Party Enemies").AddComponent<EnemyManager>();
            Call(_enemies, "Awake");
            _stage = new GameObject("Party Stage").AddComponent<StageManager>();
            Call(_stage, "Awake");
            _hero = new GameObject("Party Leader").AddComponent<HeroController>();
            Call(_hero, "Awake");
            _enemies.SetHeroTransform(_hero.transform);
            _stats = new GameObject("Party Stats").AddComponent<StatManager>();
            Call(_stats, "Awake");
            _stats.SetHeroCombat(_hero.GetComponent<HeroCombat>());
            _stats.SetDatabase(AssetDatabase.LoadAssetAtPath<EquipmentDatabaseSO>(EquipmentCollectionBuilder.DatabasePath));
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/BakedEnemies/Enemy_Goblin.prefab");
            _enemies.SetEnemyPrefab(enemyPrefab);
            _stage.LoadProgress(1, 0, false);
            _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
            BigDouble gold = _stats.Gold;
            Check(!_stats.TryTrainCompanion(CompanionRole.Mage) && _stats.Gold == gold, "Stage locks never consume recruitment gold");
            Check(_stats.TryTrainCompanion(CompanionRole.Ranger) && _stats.Gold == gold - 100
                && _stats.GetCompanionLevel(CompanionRole.Ranger) == 1 && _stats.IsCompanionDeployed(CompanionRole.Ranger),
                "The first recruitment charges once and joins the formation");
            gold = _stats.Gold;
            Check(_stats.TryTrainCompanion(CompanionRole.Ranger) && _stats.Gold == gold - 135
                && _stats.GetCompanionLevel(CompanionRole.Ranger) == 2, "Training increases the level at its displayed price");
            Check(!_stats.TryTrainCompanion((CompanionRole)100), "Invalid role input cannot purchase a companion");
            _stage.LoadProgress(5, 0, false);
            _stats.AddGold(20000, false);
            Check(_stats.TryTrainCompanion(CompanionRole.Mage) && _stats.TryTrainCompanion(CompanionRole.Priest),
                "Advanced companions can be recruited at their stage");
            Check(_stats.DeployedCompanionCount == 2 && !_stats.IsCompanionDeployed(CompanionRole.Priest)
                && !_stats.SetCompanionDeployed(CompanionRole.Priest, true), "A third recruit waits on the bench when both support slots are full");
            Check(_stats.SetCompanionDeployed(CompanionRole.Mage, false) && _stats.SetCompanionDeployed(CompanionRole.Priest, true),
                "A benched recruit can replace a resting companion");

            var party = _hero.gameObject.AddComponent<PartyManager>();
            party.Initialize(_hero, _stats);
            Check(party.GetCompanion(CompanionRole.Ranger) != null && party.GetCompanion(CompanionRole.Priest) != null,
                "Deployed companions have actual animated actors");
            SetDeployment(CompanionRole.Ranger);
            var target = Spawn(2);
            BigDouble health = target.CurrentHp;
            party.Tick(0.01f);
            Check(party.GetCompanion(CompanionRole.Ranger).ProjectileInFlight && target.CurrentHp == health,
                "The ranger launches a visible shot before its damage arrives");
            party.Tick(0.3f);
            Near(health - target.CurrentHp, _stats.TotalAtk * Companions.Power(CompanionRole.Ranger, 2),
                "The ranger's hit uses actual leader stats and its trained level");
            _stats.PurchaseUpgrades(TrainingStat.Attack, 1);
            health = target.CurrentHp;
            party.Tick(1.3f);
            party.Tick(0.3f);
            Near(health - target.CurrentHp, _stats.TotalAtk * Companions.Power(CompanionRole.Ranger, 2),
                "Leader attack upgrades immediately improve companion damage");

            party.Tick(1.3f);
            Check(party.GetCompanion(CompanionRole.Ranger).ProjectileInFlight, "A follow-up shot is pending");
            _enemies.ClearEnemies();
            var recycled = Spawn(2);
            for (int i = 0; i < 30 && recycled != target; i++) recycled = Spawn(2);
            Check(recycled == target, "The pool reuses the original target for the regression scenario");
            health = recycled.CurrentHp;
            party.Tick(0.3f);
            Check(recycled.CurrentHp == health && !party.GetCompanion(CompanionRole.Ranger).ProjectileInFlight,
                "A shot from an earlier spawn cannot damage a recycled target");

            _enemies.ClearEnemies();
            SetDeployment(CompanionRole.Mage);
            var front = Spawn(2);
            var nearby = Spawn(3);
            var distant = Spawn(5);
            health = front.CurrentHp;
            party.Tick(0.01f);
            party.Tick(0.3f);
            Near(health - front.CurrentHp, _stats.TotalAtk * Companions.Power(CompanionRole.Mage, 1), "Mage projectile damages its primary target");
            Near(health - nearby.CurrentHp, _stats.TotalAtk * Companions.Power(CompanionRole.Mage, 1), "Mage splash also damages nearby enemies");
            Check(distant.CurrentHp == health, "Mage splash cannot reach enemies beyond its radius");

            SetDeployment(CompanionRole.Priest);
            _hero.TakeDamage(100);
            health = _hero.CurrentHp;
            party.Tick(0.01f);
            Near(_hero.CurrentHp - health, _hero.MaxHp * 0.04f, "Priest heals the wounded leader by the advertised fraction");
            health = _hero.CurrentHp;
            party.Tick(1f);
            Check(_hero.CurrentHp == health, "Priest cooldown prevents healing every frame");
            _stats.SetCompanionDeployed(CompanionRole.Priest, false);
            _stats.SetCompanionDeployed(CompanionRole.Priest, true);
            party.Tick(0.01f);
            Check(_hero.CurrentHp == health, "Resting and redeploying cannot reset a heal cooldown");
            _hero.TakeDamage(_hero.MaxHp * 100);
            int actions = party.GetCompanion(CompanionRole.Priest).ActionsExecuted;
            party.Tick(10f);
            Check(_hero.IsDead && party.GetCompanion(CompanionRole.Priest).ActionsExecuted == actions,
                "Companions stop acting while the leader is dead");

            ValidatePersistence();
            ValidateBulkTraining();
            ValidateTrainedActions(party);
            ValidateBulkPersistence();
            ValidateSynergies(party);
            ValidateSynergyPreviews();
            ValidateSynergyPersistence();
            Debug.Log($"PARTY VALIDATION PASSED: {_assertions} assertions; recruitment, bulk training, formation synergies, real damage/healing/reduction, equipment previews, cooldowns and saved levels.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    private static void ValidatePersistence()
    {
        var save = SaveSystem.Instance;
        string filename = "party_validation_" + Guid.NewGuid().ToString("N") + ".json";
        Set(save, "_saveFileName", filename);
        save.SaveGame();
        _stats.LoadFromSave(1, 1, 1, 1, 0, null, null);
        Check(save.LoadGame() && _stats.GetCompanionLevel(CompanionRole.Ranger) == 2
            && _stats.GetCompanionLevel(CompanionRole.Priest) == 1 && _stats.IsCompanionDeployed(CompanionRole.Priest)
            && !_stats.IsCompanionDeployed(CompanionRole.Mage), "Save roundtrip retains trained levels and the chosen bench");
        string path = Path.Combine(Application.persistentDataPath, filename);
        var legacy = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
        legacy.companionLevels = null;
        legacy.deployedCompanions = 0;
        File.WriteAllText(path, JsonUtility.ToJson(legacy));
        Check(save.LoadGame() && _stats.GetCompanionLevel(CompanionRole.Ranger) == 0 && _stats.DeployedCompanionCount == 0,
            "Legacy saves without companions load an empty support formation");
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null, 0, CombatStance.Balanced, new[] { 10000, -1, 5 }, 127);
        Check(_stats.GetCompanionLevel(CompanionRole.Ranger) == Companions.MaxLevel && _stats.GetCompanionLevel(CompanionRole.Mage) == 0
            && _stats.DeployedCompanionMask == 5, "Invalid saved levels and deployment bits are sanitized");
        Check(!_stats.TryTrainCompanion(CompanionRole.Ranger), "Maximum-level companions cannot charge for ineffective training");
        save.DeleteSave();
    }

    private static void ResetTraining(BigDouble gold, int ranger = 1, int mage = 1, int priest = 1, int mask = 1)
    {
        _enemies.ClearEnemies();
        _stage.LoadProgress(5, 0, false);
        _stats.LoadFromSave(gold, 300, 1, 1, 0, null, null, companionLevels: new[] { ranger, mage, priest }, deployedCompanions: mask);
        Call(_hero, "Respawn");
        Set(_hero, "_protectionTimer", 0f);
    }

    private static void ValidateBulkTraining()
    {
        ResetTraining(1000000, 0, 0, 0, 0);
        _stage.LoadProgress(1, 0, false);
        Check(_stats.GetCompanionTrainingQuote(CompanionRole.Mage, int.MaxValue).Count == 0
            && _stats.PurchaseCompanionTraining(CompanionRole.Priest, 10) == 0 && _stats.Gold == 1000000,
            "Bulk modes respect recruitment stage locks without spending");
        foreach (var role in new[] { (CompanionRole)(-1), (CompanionRole)3, (CompanionRole)int.MaxValue })
            Check(_stats.GetCompanionTrainingQuote(role, int.MaxValue).Count == 0
                && _stats.PurchaseCompanionTraining(role, 10) == 0, "Invalid roles cannot buy bulk levels: " + role);
        Check(_stats.GetCompanionTrainingQuote(CompanionRole.Ranger, 0).Count == 0
            && _stats.PurchaseCompanionTraining(CompanionRole.Ranger, -1) == 0,
            "Non-positive batch requests cannot recruit or charge gold");
        Check(_stats.GetCompanionTrainingQuote(CompanionRole.Ranger, int.MaxValue).Count == 1
            && _stats.PurchaseCompanionTraining(CompanionRole.Ranger, int.MaxValue) == 1
            && _stats.GetCompanionLevel(CompanionRole.Ranger) == 1 && _stats.Gold == 999900 && _stats.IsCompanionDeployed(CompanionRole.Ranger),
            "Max recruitment still buys exactly level one at the original price and deploys once");

        for (int i = 0; i < Companions.Count; i++)
        {
            var role = (CompanionRole)i;
            ResetTraining(10000000);
            BigDouble attack = _stats.TotalAtk, health = _hero.CurrentHp;
            int training = _stats.GetGoalProgress(ExpeditionGoal.Training), mask = _stats.DeployedCompanionMask;
            int partyEvents = 0, currencyEvents = 0, statEvents = 0, goalEvents = 0;
            Action partyChanged = () => partyEvents++;
            Action currencyChanged = () => currencyEvents++;
            Action statsChanged = () => statEvents++;
            Action goalsChanged = () => goalEvents++;
            _stats.OnPartyChanged += partyChanged;
            _stats.OnCurrenciesChanged += currencyChanged;
            _stats.OnStatsRecalculated += statsChanged;
            _stats.OnGoalsChanged += goalsChanged;
            UpgradeQuote quote = _stats.GetCompanionTrainingQuote(role, 10);
            Check(quote.Count == 10 && _stats.Gold == 10000000 && _stats.GetCompanionLevel(role) == 1
                && partyEvents == 0 && currencyEvents == 0, "An affordable quote previews ten levels without mutation: " + role);
            Check(_stats.PurchaseCompanionTraining(role, 10) == 10 && _stats.GetCompanionLevel(role) == 11,
                "An affordable x10 batch adds exactly ten levels: " + role);
            BigDouble batchGold = _stats.Gold;
            Check(batchGold == (BigDouble)10000000 - quote.Cost && _stats.Diamonds == 300
                && _stats.DeployedCompanionMask == mask && _stats.TotalAtk == attack && _hero.CurrentHp == health
                && _stats.GetGoalProgress(ExpeditionGoal.Training) == training
                && partyEvents == 1 && currencyEvents == 1 && statEvents == 0 && goalEvents == 0,
                "A batch publishes one complete transaction without changing leader stats, goals or deployment: " + role);
            _stats.OnPartyChanged -= partyChanged;
            _stats.OnCurrenciesChanged -= currencyChanged;
            _stats.OnStatsRecalculated -= statsChanged;
            _stats.OnGoalsChanged -= goalsChanged;
            ResetTraining(10000000);
            for (int level = 0; level < 10; level++) Check(_stats.TryTrainCompanion(role), "Original single-level purchases remain available: " + role);
            Near(_stats.Gold, batchGold, "Ten single purchases and x10 have the same price: " + role);

            BigDouble first = Companions.Cost(role, 1), second = Companions.Cost(role, 2);
            ResetTraining(first + second);
            quote = _stats.GetCompanionTrainingQuote(role, 10);
            Check(quote.Count == 2 && quote.Cost == first + second
                && _stats.PurchaseCompanionTraining(role, 10) == 2 && _stats.Gold == 0 && _stats.GetCompanionLevel(role) == 3,
                "An exact balance buys only the two affordable levels from an x10 request: " + role);
            ResetTraining(first - 0.01);
            Check(_stats.GetCompanionTrainingQuote(role, int.MaxValue).Count == 0
                && _stats.PurchaseCompanionTraining(role, int.MaxValue) == 0 && _stats.Gold == first - 0.01,
                "A balance just below the first price cannot buy a partial level: " + role);
            ResetTraining(first);
            Check(_stats.PurchaseCompanionTraining(role, int.MaxValue) == 1 && _stats.Gold == 0 && _stats.GetCompanionLevel(role) == 2,
                "Max buys one level at its exact initial balance: " + role);

            ResetTraining(1e30, 98, 98, 98);
            quote = _stats.GetCompanionTrainingQuote(role, 10);
            Check(quote.Count == 1 && quote.Cost == Companions.Cost(role, 98)
                && _stats.PurchaseCompanionTraining(role, int.MaxValue) == 1 && _stats.GetCompanionLevel(role) == Companions.MaxLevel,
                "Oversized requests stop at level 99: " + role);
            BigDouble gold = _stats.Gold;
            Check(_stats.GetCompanionTrainingQuote(role, 10).Cost == 0 && _stats.PurchaseCompanionTraining(role, 10) == 0 && _stats.Gold == gold,
                "Maximum-level companions cannot spend on ineffective batches: " + role);
        }

        ResetTraining(new BigDouble(1, 500));
        Check(_stats.PurchaseCompanionTraining(CompanionRole.Ranger, int.MaxValue) == 98
            && _stats.GetCompanionLevel(CompanionRole.Ranger) == 99 && _stats.Gold > 0,
            "Max handles gold beyond double range and finishes after the bounded roster levels");
        ResetTraining(1e30, 1, 1, 0, 3);
        Check(_stats.PurchaseCompanionTraining(CompanionRole.Priest, 10) == 1 && !_stats.IsCompanionDeployed(CompanionRole.Priest)
            && _stats.PurchaseCompanionTraining(CompanionRole.Priest, 10) == 10 && _stats.DeployedCompanionMask == 3,
            "Recruiting and training a benched companion cannot displace a full formation");
        _stage.LoadProgress(1, 0, false);
        Check(_stats.PurchaseCompanionTraining(CompanionRole.Mage, 10) == 10,
            "Previously recruited companions can still train when loading an earlier stage");
    }

    private static void ValidateTrainedActions(PartyManager party)
    {
        ResetTraining(1e30);
        var ranger = party.GetCompanion(CompanionRole.Ranger);
        ranger.CancelAction();
        Set(ranger, "_cooldown", 0f);
        var target = Spawn(2);
        party.Tick(0.01f);
        Check(ranger.ProjectileInFlight, "A live Ranger shot is pending before bulk training");
        float cooldown = (float)ranger.GetType().GetField("_cooldown", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ranger);
        BigDouble health = target.CurrentHp;
        Check(_stats.PurchaseCompanionTraining(CompanionRole.Ranger, 10) == 10 && party.GetCompanion(CompanionRole.Ranger) == ranger
            && ranger.ProjectileInFlight && (float)ranger.GetType().GetField("_cooldown", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ranger) == cooldown,
            "Bulk training preserves the deployed actor, running cooldown and in-flight projectile");
        party.Tick(0.3f);
        Near(health - target.CurrentHp, _stats.TotalAtk * 0.45f, "An already launched shot keeps its original damage");
        health = target.CurrentHp;
        party.Tick(1.3f);
        party.Tick(0.3f);
        Near(health - target.CurrentHp, _stats.TotalAtk * 0.9f, "The next real Ranger shot uses its level-eleven damage");

        _enemies.ClearEnemies();
        SetDeployment(CompanionRole.Mage);
        var mage = party.GetCompanion(CompanionRole.Mage);
        Set(mage, "_cooldown", 0f);
        _stats.PurchaseCompanionTraining(CompanionRole.Mage, 10);
        var front = Spawn(2);
        var nearby = Spawn(3);
        health = front.CurrentHp;
        party.Tick(0.01f);
        party.Tick(0.3f);
        Near(health - front.CurrentHp, _stats.TotalAtk * 1.3f, "A bulk-trained Mage applies upgraded real primary damage");
        Near(health - nearby.CurrentHp, _stats.TotalAtk * 1.3f, "A bulk-trained Mage applies the same upgraded area damage");

        SetDeployment(CompanionRole.Priest);
        var priest = party.GetCompanion(CompanionRole.Priest);
        Set(priest, "_cooldown", 0f);
        _hero.TakeDamage(_hero.MaxHp * 0.7);
        health = _hero.CurrentHp;
        party.Tick(0.01f);
        Near(_hero.CurrentHp - health, _hero.MaxHp * 0.04f, "The original Priest heal still uses four percent HP");
        health = _hero.CurrentHp;
        Check(_stats.PurchaseCompanionTraining(CompanionRole.Priest, int.MaxValue) == 98
            && _stats.GetCompanionLevel(CompanionRole.Priest) == 99 && Companions.HealingFraction(99) == 0.15f,
            "Max training reaches the level limit while preserving the fifteen-percent healing cap");
        party.Tick(0.01f);
        Check(_hero.CurrentHp == health, "Bulk training a Priest cannot reset its running heal cooldown");
        party.Tick(4f);
        Near(_hero.CurrentHp - health, _hero.MaxHp * 0.15f, "The next actual Priest action heals the capped fraction");
        Check(Companions.HealingFraction(0) == 0 && Companions.HealingFraction(int.MaxValue) == 0.15f,
            "Healing previews cannot grant power to unowned companions or exceed the cap");
    }

    private static void ValidateBulkPersistence()
    {
        var save = SaveSystem.Instance;
        save.SaveGame();
        _stats.LoadFromSave(0, 0, 1, 1, 0, null, null);
        Check(save.LoadGame() && _stats.GetCompanionLevel(CompanionRole.Ranger) == 11
            && _stats.GetCompanionLevel(CompanionRole.Mage) == 11 && _stats.GetCompanionLevel(CompanionRole.Priest) == 99
            && _stats.DeployedCompanionMask == 4,
            "The existing save format restores bulk-trained levels, capped healing and the chosen formation");
        save.DeleteSave();
    }

    private static void ValidateSynergies(PartyManager party)
    {
        ResetTraining(1000000);
        _hero.transform.position = BattleLane.Position(0);
        BigDouble attack = _stats.TotalAtk, maximumHp = _stats.TotalHp, gold = _stats.Gold;
        Check(_stats.ActivePartySynergy == PartySynergy.None && _stats.DamageReduction == 0,
            "A single deployed companion grants no formation bonus");
        _hero.TakeDamage(maximumHp * 0.4);
        BigDouble ratio = _hero.CurrentHp / _hero.MaxHp;
        var ranger = party.GetCompanion(CompanionRole.Ranger);
        ranger.CancelAction();
        Set(ranger, "_cooldown", 0f);
        var target = Spawn(2);
        ranger.Tick(0.01f);
        float cooldown = (float)ranger.GetType().GetField("_cooldown", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ranger);
        int events = 0;
        bool completeStats = true;
        Action recalculated = () =>
        {
            events++;
            completeStats &= _stats.ActivePartySynergy == PartySynergy.Crossfire
                && _hero.GetComponent<HeroCombat>().BaseAtk == _stats.TotalAtk && _hero.MaxHp == _stats.TotalHp;
        };
        _stats.OnStatsRecalculated += recalculated;
        Check(_stats.SetCompanionDeployed(CompanionRole.Mage, true), "Deploying the Mage completes a real Ranger/Mage formation");
        _stats.OnStatsRecalculated -= recalculated;
        Check(events == 1 && completeStats, "Formation listeners see one fully recalculated build");
        Near(_stats.TotalAtk, attack * 1.15, "Crossfire increases complete leader ATK by fifteen percent");
        Near(_stats.TotalHp, maximumHp, "Crossfire leaves maximum HP unchanged");
        Near(_hero.CurrentHp / _hero.MaxHp, ratio, "Activating a synergy preserves the wounded leader's HP percentage");
        Check(ranger.ProjectileInFlight && party.GetCompanion(CompanionRole.Ranger) == ranger
            && (float)ranger.GetType().GetField("_cooldown", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ranger) == cooldown,
            "Completing a pair preserves the existing Ranger actor, cooldown and launched shot");
        BigDouble health = target.CurrentHp;
        ranger.Tick(0.3f);
        Near(health - target.CurrentHp, attack * 0.45f, "An already launched arrow keeps its pre-synergy damage");
        health = target.CurrentHp;
        ranger.Tick(1.3f);
        ranger.Tick(0.3f);
        Near(health - target.CurrentHp, attack * 1.15 * 0.45f, "The next real Ranger arrow benefits from Crossfire");
        health = target.CurrentHp;
        var combat = _hero.GetComponent<HeroCombat>();
        combat.DealDamage(target, combat.BaseAtk, false, Vector2.zero);
        Near(health - target.CurrentHp, attack * 1.15, "Actual leader damage uses the linked attack stat");
        Check(!_stats.SetCompanionDeployed(CompanionRole.Priest, true) && !_stats.SetCompanionDeployed(CompanionRole.Mage, true)
            && !_stats.SetCompanionDeployed((CompanionRole)(-1), true), "Full, repeated and invalid deployments cannot create extra bonuses");

        Check(_stats.SetCompanionDeployed(CompanionRole.Mage, false) && _stats.SetCompanionDeployed(CompanionRole.Priest, true)
            && _stats.ActivePartySynergy == PartySynergy.Trailguard, "Ranger/Priest activates Trailguard immediately");
        Near(_stats.TotalAtk, attack, "Leaving Crossfire removes its attack bonus");
        Near(_hero.MaxHp, maximumHp * 1.15, "Trailguard increases the actual maximum HP by fifteen percent");
        Near(_hero.CurrentHp / _hero.MaxHp, ratio, "Adding Trailguard changes maximum HP without healing the current percentage");
        var priest = party.GetCompanion(CompanionRole.Priest);
        Set(priest, "_cooldown", 0f);
        health = _hero.CurrentHp;
        priest.Tick(0.01f);
        Near(_hero.CurrentHp - health, maximumHp * 1.15 * 0.04f, "Actual Priest healing scales with Trailguard's increased HP");
        ratio = _hero.CurrentHp / _hero.MaxHp;
        for (int i = 0; i < 10; i++)
        {
            _stats.SetCompanionDeployed(CompanionRole.Priest, false);
            _stats.SetCompanionDeployed(CompanionRole.Priest, true);
        }
        Near(_hero.CurrentHp / _hero.MaxHp, ratio, "Repeatedly toggling the HP synergy cannot restore missing HP percentage");
        Near(_stats.TotalHp, maximumHp * 1.15, "Repeated deployment cannot stack the HP multiplier");
        Check(_stats.SetCompanionDeployed(CompanionRole.Ranger, false) && _stats.SetCompanionDeployed(CompanionRole.Mage, true)
            && _stats.ActivePartySynergy == PartySynergy.Spellward, "Mage/Priest activates Spellward immediately");
        Near(_stats.TotalHp, maximumHp, "Leaving Trailguard removes its HP bonus");
        _hero.Heal(_hero.MaxHp);
        health = _hero.CurrentHp;
        _hero.TakeDamage(100);
        Near(health - _hero.CurrentHp, 92, "Spellward reduces actual incoming damage by eight percent");
        Check(_stats.Gold == gold && _stats.Diamonds == 300 && _stats.AtkLevel == 1 && _stats.HpLevel == 1,
            "Formation changes cannot spend currencies or buy training levels");

        _hero.TakeDamage(_hero.MaxHp * 100);
        float respawn = _hero.RespawnRemaining;
        _stats.SetCompanionDeployed(CompanionRole.Mage, false);
        _stats.SetCompanionDeployed(CompanionRole.Ranger, true);
        Check(_hero.IsDead && _hero.CurrentHp == 0 && _hero.RespawnRemaining == respawn,
            "Changing the HP synergy while dead cannot heal or bypass respawning");
        ResetTraining(10000, 1, 0, 0, 1);
        attack = _stats.TotalAtk;
        Check(_stats.TryTrainCompanion(CompanionRole.Mage) && _stats.ActivePartySynergy == PartySynergy.Crossfire,
            "Recruiting the second support automatically activates its formation bonus");
        Near(_stats.TotalAtk, attack * 1.15, "Recruitment updates the actual linked build before returning");
        ResetTraining(10000, 0, 0, 0, 7);
        Check(_stats.ActivePartySynergy == PartySynergy.None && _stats.DeployedCompanionMask == 0,
            "Unowned companions in saved deployment bits cannot grant a synergy");
        ResetTraining(10000, 1, 1, 1, 7);
        Check(_stats.DeployedCompanionMask == 3 && _stats.ActivePartySynergy == PartySynergy.Crossfire,
            "Overfull saved formations are bounded to two real companions and one bonus");
    }

    private static void ValidateSynergyPreviews()
    {
        var originalDatabase = _stats.Database;
        var database = ScriptableObject.CreateInstance<EquipmentDatabaseSO>();
        var first = ScriptableObject.CreateInstance<EquipmentDataSO>();
        var second = ScriptableObject.CreateInstance<EquipmentDataSO>();
        var shield = ScriptableObject.CreateInstance<EquipmentDataSO>();
        first.itemId = "synergy_first"; first.slot = EquipmentSlot.Weapon;
        first.equipAtkBonus = 40; first.equipHpBonus = 30; first.ownAtkBonus = 5; first.ownHpBonus = 5;
        second.itemId = "synergy_second"; second.slot = EquipmentSlot.Weapon;
        second.equipAtkBonus = 100; second.equipHpBonus = 120; second.equipCritRateBonus = 0.1f;
        shield.itemId = "synergy_shield"; shield.slot = EquipmentSlot.Shield;
        shield.equipHpBonus = 200;
        database.items.AddRange(new[] { first, second, shield });
        _stats.SetDatabase(database);
        foreach (int mask in new[] { 3, 5, 6 })
        {
            ResetTraining(1000000, 1, 1, 1, mask);
            _stats.TrySetCombatStance(CombatStance.Guardian);
            shield.damageReduction = 0.2f;
            _stats.EquipItem(first);
            _stats.EquipItem(shield);
            _stats.AddOwnedItem(second.itemId, 2);
            _stats.TryEnhanceItem(second.itemId);
            _stats.SaveEquipmentLoadout(0);
            _hero.TakeDamage(100);
            BigDouble ratio = _hero.CurrentHp / _hero.MaxHp;
            var preview = _stats.PreviewEquipment(second.itemId);
            _stats.EquipItem(second);
            Near(_stats.TotalAtk, preview.Attack, "Item ATK preview matches the equipped build with synergy " + mask);
            Near(_stats.TotalHp, preview.Health, "Item HP preview includes stance, ownership, enhancement and synergy " + mask);
            Check(Mathf.Abs(_stats.TotalCritRate - preview.CritRate) < 0.00001f, "Synergies retain accurate crit previews " + mask);
            Check(_stats.TryPreviewEquipmentLoadout(0, out preview) && _stats.TryApplyEquipmentLoadout(0),
                "A saved gear set remains usable with synergy " + mask);
            Near(_stats.TotalAtk, preview.Attack, "Gear-set ATK preview matches the real synergy build " + mask);
            Near(_stats.TotalHp, preview.Health, "Gear-set HP preview matches the real synergy build " + mask);
            Near(_hero.CurrentHp / _hero.MaxHp, ratio, "Linked equipment changes preserve the wounded HP ratio " + mask);
            preview = _stats.PreviewEquipment(first.itemId, 1);
            Check(_stats.TryEnhanceItem(first.itemId), "A linked build can enhance its equipped weapon " + mask);
            Near(_stats.TotalAtk, preview.Attack, "Next-enhancement ATK preview retains the active synergy " + mask);
            Near(_stats.TotalHp, preview.Health, "Next-enhancement HP preview retains the active synergy " + mask);
            _hero.Heal(_hero.MaxHp);
            BigDouble health = _hero.CurrentHp;
            _hero.TakeDamage(100);
            Near(health - _hero.CurrentHp, mask == 6 ? 60 : 68, "Real damage stacks gear, Guardian and formation reduction " + mask);
            shield.damageReduction = 0.7f;
            _stats.RecalculateStats();
            health = _hero.CurrentHp;
            _hero.TakeDamage(100);
            Near(health - _hero.CurrentHp, 25, "Formation stacking respects the seventy-five-percent damage reduction cap " + mask);
        }
        _stats.SetDatabase(originalDatabase);
        ResetTraining(10000);
        UnityEngine.Object.DestroyImmediate(first);
        UnityEngine.Object.DestroyImmediate(second);
        UnityEngine.Object.DestroyImmediate(shield);
        UnityEngine.Object.DestroyImmediate(database);
    }

    private static void ValidateSynergyPersistence()
    {
        var save = SaveSystem.Instance;
        foreach (int mask in new[] { 3, 5, 6 })
        {
            ResetTraining(10000, 1, 1, 1, mask);
            PartySynergy synergy = _stats.ActivePartySynergy;
            BigDouble attack = _stats.TotalAtk, health = _stats.TotalHp;
            save.SaveGame();
            _stats.LoadFromSave(0, 0, 1, 1, 0, null, null);
            Check(save.LoadGame() && _stats.ActivePartySynergy == synergy && _stats.DeployedCompanionMask == mask,
                "The existing saved formation restores its synergy without a new save field " + mask);
            Near(_stats.TotalAtk, attack, "Reload restores linked combat ATK " + mask);
            Near(_stats.TotalHp, health, "Reload restores linked maximum HP " + mask);
            Check(save.LoadGame() && _stats.TotalAtk == attack && _stats.TotalHp == health,
                "Loading a formation again cannot stack its bonus " + mask);
        }
        save.DeleteSave();
        _stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
        Check(_stats.ActivePartySynergy == PartySynergy.None && _stats.TotalAtk == 25 && _stats.TotalHp == 200,
            "Legacy saves with no companions keep their original unlinked stats");
    }

    private static EnemyController Spawn(float x)
    {
        var enemy = _enemies.SpawnEnemy(new Vector2(x, BattleLane.GroundY));
        enemy.InitializeStats(10000, 1, 0);
        return enemy;
    }

    private static void SetDeployment(CompanionRole selected)
    {
        for (int i = 0; i < Companions.Count; i++)
            if ((CompanionRole)i != selected) _stats.SetCompanionDeployed((CompanionRole)i, false);
        _stats.SetCompanionDeployed(selected, true);
    }
    private static void Near(BigDouble actual, BigDouble expected, string message) => Check(Math.Abs((double)(actual - expected)) < 0.001, message);
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); _assertions++; }
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string method) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
