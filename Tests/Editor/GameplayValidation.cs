using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using BerserkIdle.Combat;
using BerserkIdle.Core;
using BerserkIdle.Equipment;
using BerserkIdle.Save;
using BerserkIdle.Skills;
using BerserkIdle.Stats;
using BerserkIdle.UI;

// Run in an isolated Unity project; never touches the player's real save.
public static class GameplayValidation
{
    private static int _assertions;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        _assertions++;
    }
    private static void Set(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);

    public static void Run()
    {
        try
        {
            ProgressionMetrics.Reset();
            var enemies = new GameObject("Enemies").AddComponent<EnemyManager>();
            var stage = new GameObject("Stage").AddComponent<StageManager>();
            stage.EnsureSubscribed();
            var hero = new GameObject("Hero").AddComponent<HeroController>();
            Call(hero, "Awake");
            enemies.SetHeroTransform(hero.transform);
            var combat = hero.GetComponent<HeroCombat>();
            var stats = new GameObject("Stats").AddComponent<StatManager>();
            stats.SetHeroCombat(combat);
            var database = ScriptableObject.CreateInstance<EquipmentDatabaseSO>();
            var sword = ScriptableObject.CreateInstance<EquipmentDataSO>();
            sword.itemId = "validation_sword";
            sword.bossDamageBonus = 0.5f;
            sword.aoeRadiusBonus = 0.2f;
            sword.rageGainBonus = 0.5f;
            sword.damageReduction = 0.2f;
            sword.lifeSteal = 0.1f;
            database.items.Add(sword);
            stats.SetDatabase(database);
            Call(stats, "Start");
            Check(stats.EquippedItems.ContainsKey(EquipmentSlot.Weapon) && stats.OwnedItems[sword.itemId] == 1,
                "A fresh character starts with owned starter equipment");
            stats.EquipItem(sword);
            Check(combat.BaseAtk == stats.TotalAtk, "ATK must reach combat");
            Check(hero.MaxHp == stats.TotalHp, "HP must reach hero");
            Check(Mathf.Abs(combat.AoeMultiplier - 1.2f) < 0.001f, "AoE build bonus");
            BigDouble max = hero.MaxHp;
            hero.TakeDamage(100);
            Check(Mathf.Abs((float)(double)(hero.CurrentHp - (max - 80))) < 0.001f, "Equipment mitigation must reduce actual incoming damage");
            BigDouble oldHp = hero.CurrentHp;
            Check(stats.TryUpgradeHp(), "HP purchase");
            Check(hero.MaxHp > max && hero.CurrentHp > oldHp, "HP upgrades preserve health ratio and improve survival");
            hero.AddRage(10);
            Check(Mathf.Abs(hero.RagePercent - 0.15f) < 0.001f, "Rage equipment modifier");

            var enemyPrefab = new GameObject("Validation Enemy");
            var enemy = enemyPrefab.AddComponent<EnemyController>();
            Set(stage, "_bossPrefab", enemyPrefab);
            enemies.SetEnemyPrefab(enemyPrefab);
            stage.LoadProgress(3, 0);
            stage.StartBossFight();
            Check(stage.State == StageState.BossFight && stage.CurrentBoss != null, "Boss spawn");
            Check(stage.CurrentBoss.IsBoss && enemies.AliveEnemyCount == 1, "Boss registered exactly once");
            Check(enemies.GetNearestEnemy(hero.transform.position, 10) == stage.CurrentBoss, "Boss is targetable");
            var boss = stage.CurrentBoss;
            BigDouble damage = combat.DealDamage(boss, 100, false, Vector2.right);
            Check(damage == 150, "Boss damage equipment bonus");
            Check(hero.CurrentHp > oldHp, "Life steal restores actual health");
            boss.transform.position = hero.transform.position;
            BigDouble beforeAttack = hero.CurrentHp;
            Set(boss, "_attackCooldown", 0f);
            boss.CentralizedUpdate(0.1f, hero.transform.position);
            Check(hero.CurrentHp < beforeAttack, "Registered boss attacks hero");
            beforeAttack = hero.CurrentHp;
            boss.Stun(2f);
            boss.CentralizedUpdate(0.1f, hero.transform.position);
            Check(hero.CurrentHp == beforeAttack, "Stun prevents incoming attacks");
            boss.TakeDamage(boss.MaxHp * 0.65, false, Vector2.right);
            Check(boss.IsEnraged, "Surviving boss enters enrage below 35 percent health");
            Set(boss, "_stunTimer", 0f);
            Set(boss, "_attackCooldown", 0f);
            boss.transform.position = hero.transform.position;
            boss.CentralizedUpdate(0.01f, hero.transform.position);
            float enrageCooldown = (float)boss.GetType().GetField("_attackCooldown", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(boss);
            Check(Mathf.Abs(enrageCooldown - 0.8f) < 0.001f, "Enraged boss attacks 50 percent faster");
            Set(boss, "_currentHp", boss.MaxHp);

            var skills = new GameObject("Skills").AddComponent<SkillManager>();
            Call(skills, "Awake");
            var locked = ScriptableObject.CreateInstance<SkillDataSO>();
            locked.unlockStage = 5;
            skills.SetSkill(2, locked);
            Check(!skills.IsSkillUnlocked(2) && !skills.TryCastSkill(2) && skills.GetCooldownRemaining(2) == 0,
                "Stage-locked skills cannot cast or consume cooldown");
            locked.unlockStage = stage.CurrentStage;
            Check(skills.IsSkillReady(2), "Skill becomes ready at its unlock stage");
            locked.unlockStage = 5;
            var thunder = ScriptableObject.CreateInstance<SkillDataSO>();
            thunder.skillType = SkillType.ThunderStrike;
            thunder.aoeRadius = 2f;
            skills.SetSkill(0, thunder);
            boss.transform.position = new Vector3(10, 0, 0);
            Check(!skills.TryCastSkill(0) && skills.IsSkillReady(0), "Out of range cannot consume cooldown");
            boss.transform.position = hero.transform.position;
            Check(skills.TryCastSkill(0), "Skill casts in actual range");
            Check(!skills.TryCastSkill(0), "Cooldown prevents repeated casting");
            var rush = ScriptableObject.CreateInstance<SkillDataSO>();
            rush.skillType = SkillType.BloodRush;
            skills.SetSkill(1, rush);
            Check(!skills.TryCastSkill(1), "Global interval prevents skill spam");
            Set(skills, "_castLock", 0f);
            Check(skills.TryCastSkill(1) && hero.AttackSpeedMultiplier > 1f, "Blood Rush supplies speed buff");

            hero.TakeDamage(hero.MaxHp * 100);
            Check(hero.IsDead && stage.State == StageState.FarmingMobs, "Death ends boss encounter");
            Check(stage.CurrentStage == 3 && enemies.AliveEnemyCount == 0, "Defeat retains stage and clears enemies");
            Set(skills, "_castLock", 0f);
            Check(!skills.TryCastSkill(1), "Dead hero cannot cast");
            Check(ProgressionMetrics.DeathsThisRun == 1 && ProgressionMetrics.BossFailures == 1, "Failure metrics");
            Call(hero, "Respawn");
            Check(!hero.IsDead && hero.CurrentHp == hero.MaxHp, "Full health respawn");
            hero.TakeDamage(100);
            Check(hero.CurrentHp == hero.MaxHp, "Respawn protection");

            stage.StartBossFight();
            boss = stage.CurrentBoss;
            combat.DealDamage(boss, boss.MaxHp * 10, false, Vector2.right);
            Check(stage.CurrentStage == 4 && stage.State == StageState.FarmingMobs, "Boss victory advances stage");
            int diamonds = stats.Diamonds;
            boss.TakeDamage(100000, false, Vector2.right);
            Check(stats.Diamonds == diamonds && stage.CurrentStage == 4, "Victory rewards exactly once");

            stage.LoadProgress(4, 15, false);
            stage.Tick(0.1f);
            Check(stage.IsBossReady && stage.State == StageState.FarmingMobs, "Farm mode waits for a manual challenge");
            var extraMob = enemies.SpawnEnemy(hero.transform.position);
            extraMob.TakeDamage(extraMob.MaxHp * 2, false, Vector2.right);
            Check(stage.KillsInCurrentWave == 15, "Extra farming cannot overflow wave progress");
            Check(stage.TryChallengeBoss() && stage.State == StageState.BossFight, "Ready boss can be challenged manually");
            Set(stage, "_bossTimer", 0.01f);
            stage.SetAutoChallengeBoss(true);
            stage.Tick(0.1f);
            Check(stage.State == StageState.FarmingMobs && stage.LastDefeatReason == "timeout", "Boss timeout returns to farming");
            Check(!stage.AutoChallengeBoss && !stage.TryChallengeBoss(), "Defeat gives the player time to prepare before retrying");

            ValidateBulkTraining(stats);
            ValidateSavedEquipmentStartup(stats, sword);
            ValidateEnemyProgression(enemies, stage, stats, enemyPrefab);
            stage.LoadProgress(7, 9, false);
            var save = SaveSystem.Instance;
            Set(save, "_saveFileName", "gameplay_validation_" + Guid.NewGuid().ToString("N") + ".json");
            save.SaveGame();
            stage.LoadProgress(1, 0);
            Check(save.LoadGame(), "Save load succeeds");
            Check(stage.CurrentStage == 7 && stage.KillsInCurrentWave == 9, "Stage and wave persisted");
            Check(!stage.AutoChallengeBoss, "Farm preference persisted");
            Check(skills.IsSkillUnlocked(2), "Loaded stage restores skill availability");
            Call(save, "CalculateOfflineReward", DateTime.UtcNow.AddHours(-1).ToString("o"), stats);
            Check(save.PendingOfflineGold > 0, "Offline rewards are available to listeners created later");
            BigDouble beforePopup = stats.Gold;
            var dialog = new GameObject("Offline dialog");
            var popup = dialog.AddComponent<OfflineRewardPopupUI>();
            Set(popup, "_panel", dialog);
            Call(popup, "Awake");
            Check(dialog.activeSelf && stats.Gold == beforePopup, "Hidden dialog displays already granted rewards without granting them twice");
            popup.ClosePopup();
            Check(!dialog.activeSelf && save.PendingOfflineGold == 0, "Closing acknowledges offline reward");
            save.DeleteSave();
            ValidateSaveRecovery(save, stats, stage);
            BigDouble trackedGold = ProgressionMetrics.GoldEarnedThisRun;
            stats.AddGold(100, false);
            Check(ProgressionMetrics.GoldEarnedThisRun == trackedGold, "Offline rewards excluded from online rate");
            ValidateGhostTrail();
            ValidatePoolLifecycle();
            Debug.Log("GAMEPLAY VALIDATION PASSED: " + _assertions + " assertions");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static void ValidateBulkTraining(StatManager stats)
    {
        stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
        UpgradeQuote quote = stats.GetUpgradeQuote(TrainingStat.Attack, 10);
        double expected = 0;
        for (int i = 0; i < 10; i++) expected += 10 * Math.Pow(1.08, i);
        Check(quote.Count == 10 && Math.Abs((double)quote.Cost - expected) < 0.00001, "Bulk price equals ten sequential purchases");
        int notifications = 0;
        Action onStats = () => notifications++;
        stats.OnStatsRecalculated += onStats;
        BigDouble before = stats.Gold;
        Check(stats.PurchaseUpgrades(TrainingStat.Attack, 10) == 10 && stats.AtkLevel == 11, "x10 purchases ten actual levels");
        Check(stats.Gold == before - quote.Cost && notifications == 1, "Bulk purchase charges once and recalculates once");
        stats.OnStatsRecalculated -= onStats;

        stats.LoadFromSave(22, 300, 1, 1, 0, null, null);
        Check(stats.PurchaseUpgrades(TrainingStat.Health, 10) == 2 && stats.HpLevel == 3, "x10 buys the affordable part of the batch");
        Check(Math.Abs((double)stats.Gold - 1.2) < 0.00001, "Partial batch leaves correct change");
        Check(stats.PurchaseUpgrades(TrainingStat.Health, 10) == 0 && stats.Gold >= 0, "Unaffordable batch cannot consume gold");

        stats.LoadFromSave(750, 300, 1, 1, 0, null, null);
        int bought = stats.PurchaseUpgrades(TrainingStat.Attack, int.MaxValue);
        Check(bought > 10 && stats.Gold >= 0 && stats.Gold < stats.GetAtkUpgradeCost(), "Max spends only affordable gold and leaves no affordable level");
        stats.LoadFromSave(new BigDouble(5, 1000), 300, 1, 1, 0, null, null);
        bought = stats.PurchaseUpgrades(TrainingStat.Attack, int.MaxValue);
        Check(bought > 10000 && stats.Gold >= 0 && stats.Gold < stats.GetAtkUpgradeCost(), "Max supports idle-game numbers beyond double range");

        stats.LoadFromSave(new BigDouble(1, 30), 300, 1, 1, 159, null, null);
        Check(stats.PurchaseUpgrades(TrainingStat.CritRate, int.MaxValue) == 1 && stats.TotalCritRate == 0.95f, "Crit batch stops at the gameplay cap");
        before = stats.Gold;
        Check(!stats.TryUpgradeCritRate() && stats.Gold == before, "Capped crit cannot charge for ineffective upgrades");
        Check(stats.GetUpgradeQuote(TrainingStat.Health, 0).Count == 0, "Empty upgrade request has no purchase");
        stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
    }

    private static void ValidateEnemyProgression(EnemyManager enemies, StageManager stage, StatManager stats, GameObject basicPrefab)
    {
        var toughPrefab = new GameObject("Validation Tough Enemy");
        var tough = toughPrefab.AddComponent<EnemyController>();
        Set(tough, "_unlockStage", 2);
        Set(tough, "_mobHealthMultiplier", 1.6f);
        Set(tough, "_mobAttackMultiplier", 1.15f);
        Set(tough, "_mobSpeedMultiplier", 0.85f);
        Set(tough, "_mobGoldMultiplier", 1.5f);
        Set(enemies, "_enemyPrefabs", new[] { toughPrefab, null });
        stage.LoadProgress(1, 0, false);
        var spawned = enemies.SpawnEnemy(Vector2.zero);
        Check(spawned != null && spawned.UnlockStage == 1, "Locked mob variants use the available starter prefab");
        stage.LoadProgress(2, 0, false);
        spawned = enemies.SpawnEnemy(Vector2.zero);
        Check(spawned != null && spawned.UnlockStage == 2, "Mob variants become available at their unlock stage");
        Check(Math.Abs((double)spawned.MaxHp - 60 * 1.18 * 1.6) < 0.001, "Tough mob health includes stage and variant scaling");
        Check(Math.Abs((double)spawned.Atk - 8 * 1.12 * 1.15) < 0.001, "Tough mob attack includes stage and variant scaling");
        var drops = new GameObject("Validation Drops").AddComponent<DropManager>();
        BigDouble before = stats.Gold;
        Call(drops, "HandleEnemyKilled", spawned);
        Check(Math.Abs((double)(stats.Gold - before) - 5 * 1.2 * 1.5) < 0.001, "Tough mobs grant the increased gold reward");
        spawned.SetBoss(true);
        before = stats.Gold;
        Call(drops, "HandleEnemyKilled", spawned);
        Check(stats.Gold == before, "Boss kills cannot also grant regular mob gold");
        spawned.OnSpawn();
        Check(!spawned.IsBoss && !spawned.IsEnraged, "Pooled enemy reuse resets boss and enrage state");
        stage.LoadProgress(1, 0, false);
        Set(enemies, "_enemyPrefab", toughPrefab);
        Check(enemies.SpawnEnemy(Vector2.zero) == null, "No unlocked prefab means no premature enemy spawn");
        Set(enemies, "_enemyPrefab", basicPrefab);
        Set(enemies, "_enemyPrefabs", null);
    }

    private static void ValidateSavedEquipmentStartup(StatManager stats, EquipmentDataSO sword)
    {
        var owned = new Dictionary<string, int> { { sword.itemId, 3 } };
        stats.LoadFromSave(1000, 300, 1, 1, 0, owned, new List<string>());
        Call(stats, "Start");
        Check(stats.EquippedItems.Count == 0, "Loading before stat startup preserves an intentionally empty loadout");
        Check(stats.OwnedItems[sword.itemId] == 3, "An empty loadout retains owned equipment and duplicate bonuses");
        stats.LoadFromSave(1000, 300, 1, 1, 0, null, null);
    }

    private static void ValidateGhostTrail()
    {
        var owner = new GameObject("Validation Ghost Owner");
        var ownerSorting = owner.AddComponent<SortingGroup>();
        ownerSorting.sortingOrder = 10;
        owner.transform.position = new Vector3(3, 2, 0);
        owner.transform.localScale = new Vector3(1.5f, 1.2f, 1);
        var visible = new GameObject("Visible Body", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        visible.transform.SetParent(owner.transform, false);
        visible.transform.localPosition = new Vector3(0.25f, 0.5f, 0);
        visible.transform.localRotation = Quaternion.Euler(0, 0, 30);
        var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        visible.sprite = sprite;
        visible.flipX = true;
        visible.sortingOrder = 50;
        var disabled = new GameObject("Disabled Gear", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        disabled.transform.SetParent(owner.transform, false);
        disabled.sprite = sprite;
        disabled.enabled = false;
        var hidden = new GameObject("Hidden Gear", typeof(SpriteRenderer));
        hidden.transform.SetParent(owner.transform, false);
        hidden.GetComponent<SpriteRenderer>().sprite = sprite;
        hidden.SetActive(false);
        var trail = owner.AddComponent<GhostTrail>();
        trail.IsEmitting = true;
        trail.Tick(0.04f);
        Check(trail.PooledGhostCount == 1 && trail.ActiveGhostCount == 1,
            "Afterimages snapshot visible character parts without disabled or hidden equipment");
        var root = (GameObject)typeof(GhostTrail).GetField("_root", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(trail);
        var ghostSorting = root.GetComponent<SortingGroup>();
        Check(ghostSorting != null && ghostSorting.sortingLayerID == ownerSorting.sortingLayerID
            && ghostSorting.sortingOrder < ownerSorting.sortingOrder,
            "Afterimages render behind the character's sorting group without tinting the living hero");
        var ghost = root.GetComponentInChildren<SpriteRenderer>();
        Check(ghost.sprite == visible.sprite && ghost.flipX == visible.flipX && ghost.sortingOrder == visible.sortingOrder - 1
            && Vector3.Distance(ghost.transform.position, visible.transform.position) < 0.001f
            && Quaternion.Angle(ghost.transform.rotation, visible.transform.rotation) < 0.001f
            && Vector3.Distance(ghost.transform.lossyScale, visible.transform.lossyScale) < 0.001f,
            "Afterimages retain the actual sprite, pose, size, facing and draw order");
        Vector3 position = ghost.transform.position;
        Quaternion rotation = ghost.transform.rotation;
        Vector3 scale = ghost.transform.lossyScale;
        float initialAlpha = ghost.color.a;
        owner.transform.position += Vector3.right * 10;
        owner.transform.localScale = Vector3.one * 3;
        trail.IsEmitting = false;
        trail.Tick(0.125f);
        Check(ghost.transform.position == position && Quaternion.Angle(ghost.transform.rotation, rotation) < 0.001f
            && Vector3.Distance(ghost.transform.lossyScale, scale) < 0.001f,
            "A moving or growing hero cannot drag or resize an earlier afterimage");
        Check(ghost.color.a > 0 && ghost.color.a < initialAlpha, "Afterimages continue fading after emission stops");
        float pausedAlpha = ghost.color.a;
        trail.Tick(0);
        trail.Tick(-1);
        Check(ghost.color.a == pausedAlpha, "Paused or negative time cannot advance afterimages");
        trail.Tick(1);
        Check(trail.ActiveGhostCount == 0 && trail.PooledGhostCount == 1, "Expired afterimages remain available for reuse");
        trail.IsEmitting = true;
        for (int i = 0; i < GhostTrail.Capacity * 2; i++) trail.Tick(0.04f);
        Check(trail.PooledGhostCount == GhostTrail.Capacity && root.transform.childCount == GhostTrail.Capacity,
            "Continuous dashing keeps the afterimage pool within its fixed capacity");
        var instances = new HashSet<int>();
        foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>()) instances.Add(renderer.GetInstanceID());
        for (int i = 0; i < GhostTrail.Capacity * 2; i++) trail.Tick(0.04f);
        bool reused = true;
        foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>())
            if (!instances.Contains(renderer.GetInstanceID())) reused = false;
        Check(reused, "Warmed afterimages reuse the same renderer instances");
        trail.IsBerserk = true;
        trail.Tick(0.04f);
        bool redGhost = false;
        foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>())
            if (renderer.enabled && renderer.color == new Color(1, 0.15f, 0.15f, 0.7f)) redGhost = true;
        Check(redGhost, "Reused afterimages pick up the current Berserk color");
        Call(trail, "OnDisable");
        Check(trail.ActiveGhostCount == 0, "Disabling the trail immediately hides its active afterimages");
        Call(trail, "OnDestroy");
        Check(root == null, "Destroying the trail releases its owned afterimage objects");
        UnityEngine.Object.DestroyImmediate(owner);
        UnityEngine.Object.DestroyImmediate(sprite);
    }

    private static void ValidatePoolLifecycle()
    {
        var pool = PoolManager.Instance;
        var prefab = new GameObject("Validation Pool Prefab");
        var instance = pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
        pool.Despawn(instance);
        pool.Despawn(instance);
        var first = pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
        var second = pool.Spawn(prefab, Vector3.one, Quaternion.identity);
        Check(first != second, "Returning an object twice cannot lend the same instance to two active spawns");
        Check(first.activeSelf && second.activeSelf, "Concurrent pooled spawns remain independently active");

        var delayedReturn = (IEnumerator)pool.GetType().GetMethod("DespawnRoutine", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(pool, new object[] { first, 1f });
        Check(delayedReturn.MoveNext(), "A delayed pool return waits before reclaiming its object");
        pool.Despawn(first);
        var reused = pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
        Check(reused == first, "A returned object can be reused while an earlier delay is pending");
        delayedReturn.MoveNext();
        Check(reused.activeSelf, "A delayed return from an earlier spawn cannot disable the reused object");

        var customParent = new GameObject("Validation Pool Parent");
        var unrelated = new GameObject("Unmanaged Child");
        unrelated.transform.SetParent(customParent.transform);
        var customPrefab = new GameObject("Validation Custom Pool Prefab");
        var customInstance = pool.Spawn(customPrefab, Vector3.zero, Quaternion.identity, customParent.transform);
        pool.Despawn(second);
        pool.ClearAll();
        Check(first == null && second == null && customInstance == null,
            "Clearing pools destroys both active objects and returned objects");
        Check(customParent != null && unrelated != null,
            "Clearing pools preserves caller-owned parents and unrelated children");
        var fresh = pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
        Check(fresh != null && fresh.activeSelf, "A cleared pool can immediately create a fresh instance");
        pool.ClearAll();
        UnityEngine.Object.DestroyImmediate(prefab);
        UnityEngine.Object.DestroyImmediate(customPrefab);
        UnityEngine.Object.DestroyImmediate(customParent);
    }

    private static void ValidateSaveRecovery(SaveSystem save, StatManager stats, StageManager stage)
    {
        string fileName = "save_recovery_validation_" + Guid.NewGuid().ToString("N") + ".json";
        Set(save, "_saveFileName", fileName);
        string path = Path.Combine(Application.persistentDataPath, fileName);
        string backup = path + ".bak";
        string temporary = path + ".tmp";
        stats.LoadFromSave(1111, 333, 4, 5, 2, null, null);
        stage.LoadProgress(9, 7, false);
        save.SaveGame();
        string firstCommit = File.ReadAllText(path);
        stats.AddGold(500, false);
        stats.AddDiamonds(50);
        stage.LoadProgress(10, 3, true);
        save.SaveGame();
        Check(File.Exists(backup) && File.ReadAllText(backup) == firstCommit,
            "Each save commit keeps the previous complete save as a backup");

        File.WriteAllText(path, "{truncated");
        Check(save.LoadGame(), "A damaged primary save recovers from its complete backup");
        Check(stats.Gold == 1111 && stats.Diamonds == 333 && stats.AtkLevel == 4 && stats.HpLevel == 5
            && stage.CurrentStage == 9 && stage.KillsInCurrentWave == 7 && !stage.AutoChallengeBoss,
            "Recovery restores currencies, upgrades, stage progress and farm preference together");
        Check(File.ReadAllText(backup) == firstCommit,
            "Repairing a damaged primary preserves the known-good backup");

        stats.AddGold(250, false);
        save.SaveGame();
        File.WriteAllText(temporary, "{interrupted write");
        stats.LoadFromSave(0, 0, 1, 1, 0, null, null);
        Check(save.LoadGame() && stats.Gold == 1361,
            "An interrupted temporary write cannot replace the latest committed progress");
        Check(!File.Exists(temporary), "A successful save removes its temporary write file");
        File.Delete(path);
        Check(save.LoadGame() && stats.Gold == 1361,
            "A missing primary save can also recover from the backup");

        File.WriteAllText(path, "{}");
        File.WriteAllText(backup, "{broken backup");
        BigDouble before = stats.Gold;
        int beforeStage = stage.CurrentStage;
        Check(!save.LoadGame() && stats.Gold == before && stage.CurrentStage == beforeStage,
            "Invalid save files cannot silently replace an active game with zeroed data");
        File.WriteAllText(temporary, "{unfinished");
        save.DeleteSave();
        Check(!File.Exists(path) && !File.Exists(backup) && !File.Exists(temporary),
            "Deleting a save also removes its backup and interrupted write file");
    }
}
