# EndlessMinimal

A 2D side-scrolling idle combat game with left-to-right progression inspired by Endless Frontier, displayed in a **9:16** portrait phone layout. All game UI and project documentation are in English.

## Running the project

1. Install **Unity 2022.3.62f3** through Unity Hub.
2. Clone the repository and add the project folder to Unity Hub.
3. Wait for Unity to download packages and import assets.
4. Open `Assets/_Project/Scenes/CombatDemo.unity`, set the Game view to **9:16**, and press **Play**.

Use **Berserk Idle → Prepare Combat Demo** to rebuild the battlefield, configure the camera, and reconnect UI references when needed. Save the scene after using this tool.

UI sprites, fonts and combat particle prefabs are configured in `Assets/Resources/CombatPresentation.asset`. **Berserk Idle → Rebuild Combat Presentation** restores these references from the imported GUI Pro and Epic Toon packs.

Use **Berserk Idle → Capture GUI Pro Screenshots** from Edit Mode to save eight **1080×1920** PNGs covering combat, the stage-six boss, Skill Training, Journey, Equipment Details, Gear Sets, summon results and offline rewards. Each run creates a dated folder under `Captures`, uses a temporary save, runs while the Editor is in the background and waits for UI transitions to finish before rendering. It returns to Edit Mode when complete. The same capture can run in an isolated project with `-batchmode -force-d3d11 -executeMethod BerserkIdle.Editor.GUIProUICapture.Run`; batch mode exits successfully only after all eight images are written.

## Current features

- The hero automatically advances, finds targets, dashes, and deals area damage; enemies spawn ahead and line up to fight.
- Parallax sky, mountain, forest, and ground layers scroll behind a camera that follows horizontally.
- Dash afterimages use a bounded pool, preserve their captured poses, and are cleaned up when the scene unloads.
- Rage, Berserk, four-hit combos, and finishers that expose enemies to extra damage.
- GUI Pro panels and icons, animated button presses and dialogs, and pooled Epic Toon combat effects with a shared limit of 24 active instances.
- Monster farming, Auto Boss, stage progression, enraged bosses, and Ground Slam attacks that can be interrupted with stuns.
- Boss traits rotate from stage 6: Bulwark armor breaks during stuns or finisher exposure, Blooddrinker heals only when Ground Slam causes damage, and Ravager attacks faster with shorter Slam recovery. The wave header previews each trait and Journey explains how to counter it.
- Manual Ground Slam dodging through Journey: backstep beyond the warning, hold until impact, and resume combat automatically. A successful dodge arms a four-second +50% counterstrike for the next landed sword hit, with a six-second dodge cooldown.
- A 22-step Journey guides training, recruitment, equipment, skill mastery and first clears through boss 100, with one-time rewards and direct navigation.
- A scrollable Journey journal in Goals shows claimed, current and future objectives, rewards, and direct actions for skills and saved equipment sets.
- Boss defeat recovery remembers the failed build, recommends ATK or HP improvements, and offers an explicit return to Auto Boss after preparation.
- Every fifth first-clear boss grants bonus equipment, progressing from Rare at stage 5 to Mythic at stage 30, with persistent loot inspection and replay protection.
- Retreat from boss fights to farm and adjust your build; purchases, summon results, and the Auto Skills preference save immediately.
- Goblins, Skeletons, and three elite types: Armored, Frenzied, and Regenerating.
- Six skills with manual or automatic casting, plus four combat stances for different builds.
- Independent skill training from level 1 to 10 with gold, next-level damage previews, longer Blood Rush speed boosts, saved levels, and no cooldown resets when upgrading.
- Recruit and upgrade a Ranger, Mage, and Priest; deploy two companions to support the party leader.
- Party training offers independent x1 / x10 / Max batches, affordable total prices, next-batch damage/healing previews, single-level recruitment, and immediate saving without resetting companion cooldowns.
- Deployed companion pairs grant tactical synergies: Ranger + Mage adds 15% ATK, Ranger + Priest adds 15% HP, and Mage + Priest adds 8% damage reduction; swapping preserves the leader's HP percentage.
- Regions change every 10 stages through Frontier Forest, Dusk Forest, and Frostlands; the frozen region has its own snowy forest and icy path.
- Expedition Goals track enemy defeats, boss victories, hero training, and elite defeats across 24 reward milestones, with saved progress and claim notifications.
- Gold upgrades in x1 / x10 / Max batches, equipment that changes appearance and stats, and Gacha summons.
- Optional Auto Training from stage 5 buys ATK, HP, or balanced levels while farming, keeps a 100-gold reserve, and pauses during boss fights or respawning.
- Equipment enhancement from +0 to +20, item details with next-level bonuses, and total hero stat comparisons before equipping.
- Two saved equipment sets, FARM and BOSS, with full ATK/HP/crit previews, immediate saving, current enhancement levels, and one-click switching that preserves HP percentage.
- Every weapon has Common, Rare, Epic, Legendary, and Mythic qualities with shared visuals, independent ownership and enhancement, quality previews, and inventory filters.
- Equipment search matches names, categories, slots and qualities as you type, combines with both inventory filters, shows matching counts and empty-result guidance, and resets all filters with one click.
- Adding weapon sprites expands the collection automatically while preserving existing item IDs and save progress.
- Autosave, backup saves, offline rewards, and respawning.

See [GAMEPLAY.md](GAMEPLAY.md) for detailed mechanics and validation instructions.

## Project structure

- `Assets/Scripts`: combat, stats, skills, equipment, save data, and UI logic.
- `Assets/Editor`: tools for scene preparation, equipment collection building, and enemy animation baking.
- `Assets/_Project/EquipmentSources/Weapons`: drop new weapon images into a category folder to generate all five qualities; see its [source guide](Assets/_Project/EquipmentSources/Weapons/README.md).
- `Assets/_Project`: game scenes, prefabs, and data.
- `Assets/Resources/SideScroll`: background layers for the side-scrolling battlefield.
- `Packages` and `ProjectSettings`: Unity packages and configuration required to open the project.
- `Tests/Editor`: gameplay, scene, combat, side-scrolling, simulated play, capture, and build validation.
- `Tools/GenerateFrostScenery.py`: regenerates four frozen background layers from the original images; requires Pillow.

## Validation

Run validation in **a project copy with a distinct `productName`** to keep test data separate from player progress. Copy the C# files from `Tests/Editor` into the copy's `Assets/Editor` folder, then run Unity in batch mode using the entry points listed in [GAMEPLAY.md](GAMEPLAY.md).

On Windows, use the following command with the path to an existing validation copy. The script synchronizes assets, prepares the scene, runs eighteen validation suites, and adds a build when `-Build` is supplied:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tests\Editor\RunGameplayChecks.ps1 -ValidationRoot 'D:\UnityValidation\Minimal' -Build
```

The nineteen validation steps cover companion recruitment, bulk training and formation synergies, boss traits and their counterplay, region transitions, goal and Journey rewards, defeat recovery and retreats, automatic training, milestone boss loot, manual boss dodging, saved equipment sets, skill training, equipment enhancement and save migration, weapon qualities and automatic catalogue expansion, equipment search and combined filters, **600 seconds of simulated play**, **1080×1920** screenshots, and a **Windows x64** build.

Unity caches, logs, builds, and machine-specific settings are excluded by `.gitignore`. Unity regenerates its caches when the project opens.
