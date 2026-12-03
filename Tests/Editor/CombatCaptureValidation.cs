using System;
using System.IO;
using System.Reflection;
using BerserkIdle.Combat;
using BerserkIdle.Editor;
using BerserkIdle.Save;
using BerserkIdle.UI;
using BerserkIdle.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;

[InitializeOnLoad]
public static class CombatCaptureValidation
{
    private const string RunningKey = "BerserkIdle.CaptureValidation.Running";
    private static int _phase;
    private static int _waitFrame;
    private static double _deadline;

    static CombatCaptureValidation() => EditorApplication.update += Update;

    public static void Run()
    {
        EditorSceneManager.OpenScene(CombatDemoSetup.ScenePath);
        var save = new SerializedObject(UnityEngine.Object.FindObjectOfType<SaveSystem>());
        save.FindProperty("_saveFileName").stringValue = "capture_validation_" + Guid.NewGuid().ToString("N") + ".json";
        save.ApplyModifiedPropertiesWithoutUndo();
        SessionState.SetBool(RunningKey, true);
        EditorApplication.isPlaying = true;
    }

    private static void Update()
    {
        if (!SessionState.GetBool(RunningKey, false)) return;
        try
        {
            if (_deadline == 0) _deadline = EditorApplication.timeSinceStartup + 90;
            if (EditorApplication.timeSinceStartup > _deadline) throw new Exception("Capture validation timed out.");
            if (!EditorApplication.isPlaying || Time.frameCount < 8 || Time.frameCount < _waitFrame) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new Exception("Capture requires graphics enabled.");
            if (_phase == 0)
            {
                Time.timeScale = 0;
                SkillManager.Instance.SetAutoCast(false);
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                EnemyManager.Instance.ClearEnemies();
                for (int i = 0; i < 3; i++)
                {
                    var enemy = EnemyManager.Instance.SpawnEnemy(new Vector2(hero.transform.position.x + 3.2f + i * 1.6f, BattleLane.GroundY));
                    enemy.CentralizedUpdate(0.05f, hero.transform.position);
                }
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Training);
                UnityEngine.Object.FindObjectOfType<TrainingTabUI>().CyclePurchaseMode();
                _phase = 1;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 1)
            {
                CheckStanceLayout();
                Capture("combat-training.png");
                Capture("combat-side-scroll.png");
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Inventory);
                _phase = 2;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 2)
            {
                Capture("combat-inventory.png");
                UnityEngine.Object.FindObjectOfType<InventoryTabUI>().GetComponent<ScrollRect>().verticalNormalizedPosition = 0f;
                _phase = 3;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 3)
            {
                Capture("combat-inventory-bottom.png");
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Gacha);
                _phase = 4;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 4)
            {
                Capture("combat-gacha.png");
                var gacha = new SerializedObject(UnityEngine.Object.FindObjectOfType<GachaTabUI>());
                ((Button)gacha.FindProperty("_pull10Btn").objectReferenceValue).onClick.Invoke();
                _phase = 5;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 5)
            {
                var gacha = new SerializedObject(UnityEngine.Object.FindObjectOfType<GachaTabUI>());
                var results = (GameObject)gacha.FindProperty("_resultPanel").objectReferenceValue;
                Canvas.ForceUpdateCanvases();
                foreach (var label in results.GetComponentsInChildren<TextMeshProUGUI>())
                {
                    label.ForceMeshUpdate();
                    if (label.isTextOverflowing)
                        throw new Exception("Gacha result text overflows: " + label.name + " / " + label.text);
                }
                Capture("combat-gacha-results.png");
                UnityEngine.Object.FindObjectOfType<GachaTabUI>().CloseResultPanel();
                UnityEngine.Object.FindObjectOfType<UIManager>().SwitchTab(NavTab.Training);
                StageManager stage = StageManager.Instance;
                stage.LoadProgress(1, 15, false);
                stage.TryChallengeBoss();
                SkillManager.Instance.SetAutoCast(false);
                UnityEngine.Object.FindObjectOfType<HeroController>().enabled = false;
                stage.CurrentBoss.transform.position = UnityEngine.Object.FindObjectOfType<HeroController>().transform.position + Vector3.right * 1.8f;
                stage.CurrentBoss.CentralizedUpdate(0.06f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                _phase = 6;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 6)
            {
                Capture("combat-boss.png");
                var skills = SkillManager.Instance;
                skills.SetSkill(0, skills.EquippedSkills[0]);
                if (!skills.TryCastSkill(0)) throw new Exception("Cannot capture the skill effect.");
                skills.GetComponent<SkillVisuals>().Tick(0.15f);
                StageManager.Instance.CurrentBoss.CentralizedUpdate(0.06f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                Canvas.ForceUpdateCanvases();
                Capture("combat-skill.png");
                var boss = StageManager.Instance.CurrentBoss;
                boss.TakeDamage(boss.MaxHp * 0.55, false, Vector2.right);
                boss.CentralizedUpdate(0.06f, UnityEngine.Object.FindObjectOfType<HeroController>().transform.position);
                _phase = 7;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 7)
            {
                Capture("combat-enrage.png");
                StageManager.Instance.LoadProgress(3, 0, false);
                ClearCombatCosmetics();
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                int eliteIndex = 0;
                for (int i = 0; i < 21; i++)
                {
                    var enemy = EnemyManager.Instance.SpawnEnemy(new Vector2(hero.transform.position.x + 40f, BattleLane.GroundY));
                    if (enemy.IsElite)
                    {
                        enemy.transform.position = BattleLane.Position(hero.transform.position.x + 2.2f + eliteIndex++ * 1.8f);
                        enemy.CentralizedUpdate(0f, hero.transform.position);
                    }
                    else BerserkIdle.Core.PoolManager.Instance.Despawn(enemy.gameObject);
                }
                _phase = 8;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 8)
            {
                Capture("combat-elites.png");
                StageManager.Instance.LoadProgress(2, 15, false);
                StageManager.Instance.TryChallengeBoss();
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                var boss = StageManager.Instance.CurrentBoss;
                boss.transform.position = hero.transform.position + Vector3.right * 1.2f;
                typeof(EnemyController).GetField("_heavyAttackCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(boss, 0f);
                boss.CentralizedUpdate(0.01f, hero.transform.position);
                boss.CentralizedUpdate(0f, hero.transform.position);
                boss.CentralizedUpdate(1f, hero.transform.position);
                _phase = 9;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 9)
            {
                var boss = StageManager.Instance.CurrentBoss;
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                CheckVisibleSprite(boss.GetComponent<SpriteRenderer>().sprite);
                CheckBossTelegraph(boss, hero);
                Capture("combat-boss-windup.png");
                boss.Stun(2);
                boss.CentralizedUpdate(0f, hero.transform.position);
                _phase = 10;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 10)
            {
                Capture("combat-boss-interrupted.png");
                StageManager.Instance.LoadProgress(2, 15, false);
                StageManager.Instance.TryChallengeBoss();
                var boss = StageManager.Instance.CurrentBoss;
                var hero = UnityEngine.Object.FindObjectOfType<HeroController>();
                boss.transform.position = hero.transform.position + Vector3.right * 1.2f;
                typeof(EnemyController).GetField("_heavyAttackCooldown", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(boss, 0f);
                boss.CentralizedUpdate(0.01f, hero.transform.position);
                Vector2 strikeCenter = boss.HeavyAttackCenter;
                boss.CentralizedUpdate(boss.WindupDuration + 0.01f, hero.transform.position);
                if (boss.HeavyAttacksExecuted != 1 || boss.InterruptCount != 0)
                    throw new Exception("Impact capture must show a fresh, uninterrupted heavy attack.");
                boss.CentralizedUpdate(0f, hero.transform.position);
                var visuals = SkillManager.Instance.GetComponent<SkillVisuals>();
                visuals.Tick(0.2f);
                bool centeredShockwave = false;
                foreach (var line in visuals.GetComponentsInChildren<LineRenderer>())
                    if (line.enabled && Vector2.Distance(line.transform.position, strikeCenter) < 0.001f)
                        centeredShockwave = true;
                if (!centeredShockwave) throw new Exception("The impact shockwave must expand from the locked warning center.");
                _phase = 11;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            if (_phase == 11)
            {
                Capture("combat-boss-impact.png");
                SkillManager.Instance.GetComponent<SkillVisuals>().Tick(SkillVisuals.BossImpactDuration);
                UnityEngine.Object.FindObjectOfType<OfflineRewardPopupUI>().ShowPopup(TimeSpan.FromMinutes(2), 250);
                _phase = 12;
                _waitFrame = Time.frameCount + 3;
                return;
            }
            Capture("combat-offline.png");
            SaveSystem.Instance.DeleteSave();
            SessionState.SetBool(RunningKey, false);
            Debug.Log("CAPTURE VALIDATION PASSED: portrait training, stances, inventory scrolling, gacha rewards, boss, skill, enrage, elites, locked ground-target windup, impact, interrupt and offline screenshots rendered.");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            SessionState.SetBool(RunningKey, false);
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static void CheckStanceLayout()
    {
        var training = UnityEngine.Object.FindObjectOfType<TrainingTabUI>();
        var stats = BerserkIdle.Stats.StatManager.Instance;
        for (int i = 0; i < 4; i++)
        {
            stats.TickStanceCooldown(6);
            training.CycleCombatStance();
            Canvas.ForceUpdateCanvases();
            foreach (var label in training.GetComponentsInChildren<TextMeshProUGUI>())
            {
                label.ForceMeshUpdate();
                if (label.isTextOverflowing) throw new Exception("Training text overflows: " + label.name + " / " + label.text);
            }
        }
        stats.TickStanceCooldown(6);
        training.RefreshUI();
    }

    private static void ClearCombatCosmetics()
    {
        var visuals = SkillManager.Instance.GetComponent<SkillVisuals>();
        if (visuals != null) visuals.Tick(2);
        foreach (var popup in UnityEngine.Object.FindObjectsOfType<DamagePopup>())
            BerserkIdle.Core.PoolManager.Instance.Despawn(popup.gameObject);
    }

    private static void CheckVisibleSprite(Sprite sprite)
    {
        if (sprite == null) throw new Exception("The boss has no visible windup pose.");
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(sprite.texture.width, sprite.texture.height, 0, RenderTextureFormat.ARGB32);
        var sample = new Texture2D((int)sprite.rect.width, (int)sprite.rect.height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(sprite.texture, target);
            RenderTexture.active = target;
            sample.ReadPixels(sprite.rect, 0, 0);
            sample.Apply();
            foreach (var pixel in sample.GetPixels32()) if (pixel.a > 64) return;
            throw new Exception("The boss windup sprite is fully transparent.");
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(sample);
        }
    }

    private static void CheckBossTelegraph(EnemyController boss, HeroController hero)
    {
        var view = boss.GetComponent<EnemyIntentView>();
        if (view == null) throw new Exception("The boss telegraph view is missing.");

        var labelField = typeof(EnemyIntentView).GetField("_label", BindingFlags.Instance | BindingFlags.NonPublic);
        var ringObject = view.transform.Find("Combat Intent Ring");
        var ring = ringObject != null ? ringObject.GetComponent<LineRenderer>() : null;
        var label = labelField != null ? labelField.GetValue(view) as TextMeshPro : null;
        if (ring == null || !ring.enabled) throw new Exception("The boss danger-area ring is not visible.");
        if (label == null || !label.gameObject.activeInHierarchy) throw new Exception("The boss windup label is not visible.");

        float awayFromHero = (label.transform.position.x - boss.HeavyAttackCenter.x)
            * (hero.transform.position.x <= boss.HeavyAttackCenter.x ? 1f : -1f);
        if (awayFromHero < EnemyController.HeavyAttackRadius * 0.5f)
            throw new Exception("The boss windup label should sit beside the warning ring, away from the hero and health bar.");

        float markedRadius = Vector2.Distance(ring.GetPosition(0), boss.HeavyAttackCenter);
        if (Mathf.Abs(markedRadius - EnemyController.HeavyAttackRadius) > 0.01f)
            throw new Exception("The visual windup ring must match the real heavy-attack danger radius.");

        var timerField = typeof(EnemyController).GetField("_windupTimer", BindingFlags.Instance | BindingFlags.NonPublic);
        if (timerField == null) throw new Exception("Boss windup timer is missing.");
        float remaining = boss.WindupRemaining;
        Vector3 heroPosition = hero.transform.position;
        try
        {
            Vector2 strikeCenter = boss.HeavyAttackCenter;
            hero.transform.position = (Vector3)(strikeCenter + Vector2.right * (EnemyController.HeavyAttackRadius + 1f));
            view.Refresh(boss, hero.transform.position);
            if (Mathf.Abs(Vector2.Distance(ring.GetPosition(0), strikeCenter) - EnemyController.HeavyAttackRadius) > 0.01f)
                throw new Exception("The visible danger area must stay locked when the hero moves outside it.");

            timerField.SetValue(boss, boss.WindupDuration);
            view.Refresh(boss, hero.transform.position);
            float earlyWidth = ring.startWidth;

            timerField.SetValue(boss, boss.WindupDuration * 0.15f);
            view.Refresh(boss, hero.transform.position);
            if (ring.startWidth <= earlyWidth + 0.02f)
                throw new Exception("The boss telegraph ring should grow more urgent as its attack approaches.");
            if (Mathf.Abs(Vector2.Distance(ring.GetPosition(0), boss.HeavyAttackCenter) - markedRadius) > 0.01f)
                throw new Exception("The animated boss telegraph must keep its danger radius fixed.");
        }
        finally
        {
            hero.transform.position = heroPosition;
            timerField.SetValue(boss, remaining);
            view.Refresh(boss, hero.transform.position);
        }
    }

    private static void Capture(string filename)
    {
        Camera camera = Camera.main;
        Canvas canvas = UnityEngine.Object.FindObjectOfType<UIManager>().GetComponent<Canvas>();
        RenderMode previousMode = canvas.renderMode;
        float previousDistance = canvas.planeDistance;
        var target = new RenderTexture(1080, 1920, 24);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        camera.targetTexture = target;
        camera.aspect = 9f / 16f;
        camera.GetComponent<CameraFollow2D>().SnapToTarget();
        var battlefield = UnityEngine.Object.FindObjectOfType<SideScrollBattlefield>();
        if (battlefield != null) battlefield.UpdateLayers(camera.transform.position.x);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 5;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active = target;
        var texture = new Texture2D(1080, 1920, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, 1080, 1920), 0, 0);
        texture.Apply();
        string directory = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Captures");
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory, filename), texture.EncodeToPNG());
        RenderTexture.active = previousActive;
        camera.targetTexture = previousTarget;
        canvas.renderMode = previousMode;
        canvas.planeDistance = previousDistance;
        UnityEngine.Object.Destroy(texture);
        target.Release();
        UnityEngine.Object.Destroy(target);
    }
}
