# EndlessMinimal

A 2D side-scrolling idle combat game with left-to-right progression inspired by Endless Frontier, displayed in a **9:16** portrait phone layout. All game UI and project documentation are in English.

## Running the project

1. Install **Unity 2022.3.62f3** through Unity Hub.
2. Clone the repository and add the project folder to Unity Hub.
3. Wait for Unity to download packages and import assets.
4. Open `Assets/_Project/Scenes/CombatDemo.unity`, set the Game view to **9:16**, and press **Play**.

Use **Berserk Idle → Prepare Combat Demo** to rebuild the battlefield, configure the camera, and reconnect UI references when needed. Save the scene after using this tool.

## Current features

- The hero automatically advances, finds targets, dashes, and deals area damage; enemies spawn ahead and line up to fight.
- Parallax sky, mountain, forest, and ground layers scroll behind a camera that follows horizontally.
- Dash afterimages use a bounded pool, preserve their captured poses, and are cleaned up when the scene unloads.
- Rage, Berserk, four-hit combos, and finishers that expose enemies to extra damage.
- Monster farming, Auto Boss, stage progression, enraged bosses, and Ground Slam attacks that can be interrupted with stuns.
- Goblins, Skeletons, and three elite types: Armored, Frenzied, and Regenerating.
- Six skills with manual or automatic casting, plus four combat stances for different builds.
- Recruit and upgrade a Ranger, Mage, and Priest; deploy two companions to support the party leader.
- Regions change every 10 stages through Frontier Forest, Dusk Forest, and Frostlands; the frozen region has its own snowy forest and icy path.
- Expedition Goals track enemy defeats, boss victories, hero training, and elite defeats across 24 reward milestones, with saved progress and claim notifications.
- Gold upgrades in x1 / x10 / Max batches, equipment that changes appearance and stats, and Gacha summons.
- Equipment enhancement from +0 to +20, item details with next-level bonuses, and total hero stat comparisons before equipping.
- Every weapon has Common, Rare, Epic, Legendary, and Mythic qualities with shared visuals, independent ownership and enhancement, quality previews, and inventory filters.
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

On Windows, use the following command with the path to an existing validation copy. The script synchronizes assets, prepares the scene, runs ten validation suites, and adds a build when `-Build` is supplied:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tests\Editor\RunGameplayChecks.ps1 -ValidationRoot 'D:\UnityValidation\Minimal' -Build
```

The eleven validation steps cover companions, region transitions, goal rewards, equipment enhancement and save migration, weapon qualities and automatic catalogue expansion, **600 seconds of simulated play**, **1080×1920** screenshots, and a **Windows x64** build.

Unity caches, logs, builds, and machine-specific settings are excluded by `.gitignore`. Unity regenerates its caches when the project opens.
