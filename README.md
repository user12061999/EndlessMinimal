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
- Five regional bosses use distinct names, palettes and sizes with the existing baked boss animation: Forest Warlord, Dusk Reaper, Rime Tyrant, Cinder Colossus and Tide Guardian. Their Slams retain the usual warning and Perfect Dodge timing. Shadow Veil has ripples, Frozen Ground has angular ice edges, Burning Ground has flickering flame spikes, and Undertow has rolling waves. Dusk leaves a sword-slowing veil, Frost slows movement and swords, Cinder burns the ground and Tide leaves damaging undertow. Ground effects last three seconds, stay at the marked position, and disappear when the boss is stunned. Journey offers **CLEAR GROUND** for a ready stun in range; selected Auto stuns can also dispel effects. A successful dodge keeps the leader safely outside until the boss comes within sword range or the ground clears.
- Manual Ground Slam dodging through Journey: backstep beyond the warning, hold until impact, and resume combat automatically. A successful dodge arms a four-second +50% counterstrike for the next landed sword hit, with a six-second dodge cooldown. Taps for a replaced warning or boss spawn refresh the guide without spending a dodge or cancelling the current combo.
- Perfect Dodge rewards timing the final **0.5 seconds** of Ground Slam with a **+100% sword counterstrike**. Journey displays the live cast meter and gold timing zone; the Dodge button, boss header and ground warning turn gold together. The bonus requires actually avoiding the impact.
- A 22-step Journey guides training, recruitment, equipment, skill mastery and first clears through boss 100, with one-time rewards and direct navigation.
- A scrollable Journey journal in Goals shows claimed, current and future objectives, rewards, and direct actions for skills and saved equipment sets.
- Boss defeat recovery remembers the failed build, recommends ATK or HP improvements, and offers an explicit return to Auto Boss after preparation.
- Every fifth first-clear boss grants bonus equipment, progressing from Rare at stage 5 to Mythic at stage 30, with persistent loot inspection and replay protection.
- Retreat from boss fights to farm and adjust your build; purchases, summon results, and the Auto Skills preference save immediately.
- Goblins, Skeletons, and three elite types: Armored, Frenzied, and Regenerating.
- Eight regional variants of Goblins and Skeletons have their own names, palettes and combat tuning, including faster Raiders and armored Wardens. Regional bonuses reset on pooled reuse and combine with normal elite affixes.
- Six skills with manual or automatic casting, plus four combat stances for different builds.
- Individual Auto choices in Skill Training: reserve any unlocked skill for manual taps while the others keep casting. Hold both stun skills to attempt Perfect Dodge with Auto enabled; the HUD marks manual skills and shows the selected/unlocked count. Choices save immediately and survive reloads.
- Contextual boss interrupts: when Dodge is recovering inside a Ground Slam warning, Journey offers a ready stun in range and names the skill before casting it. Eligible stun buttons turn gold with an INTERRUPT badge; cooldowns, the shared cast lock and actual boss range determine availability. Auto holds stuns when the charging boss is outside their range.
- Independent skill training from level 1 to 10 with gold, next-level damage previews, longer Blood Rush speed boosts, saved levels, and no cooldown resets when upgrading.
- Recruit and upgrade a Ranger, Mage, and Priest; deploy two companions to support the party leader.
- Party training offers independent x1 / x10 / Max batches, affordable total prices, next-batch damage/healing previews, single-level recruitment, and immediate saving without resetting companion cooldowns.
- Deployed companion pairs grant tactical synergies: Ranger + Mage adds 15% ATK, Ranger + Priest adds 15% HP, and Mage + Priest adds 8% damage reduction; swapping preserves the leader's HP percentage.
- Regions change every 10 stages through Frontier Forest, Dusk Forest, Frostlands, Ashen Badlands and Sunken Ruins, then repeat from stage 51. The frozen forest, volcanic landscape and ruined columns use separate parallax layers.
- Ambient music, nine combat/UI sound cues, and an **AUDIO** dialog beside the stage title. Separate volume and On/Off choices save on the device; the sound pool has at most eight effect voices plus one looping music source.
- Expedition Goals track enemy defeats, boss victories, hero training, and elite defeats across 24 reward milestones, with saved progress and claim notifications.
- Gold upgrades in x1 / x10 / Max batches, equipment that changes appearance and stats, and Gacha summons.
- ATK/HP training prices grow by 8% per level, reduced from 10% while retaining their 6% exponential stat growth. Boss gold equals twenty base mob rewards at the current stage, so both gold sources grow by 20% per stage; diamonds and milestone equipment keep their existing rules.
- Optional Auto Training from stage 5 buys ATK, HP, or balanced levels while farming, keeps a 100-gold reserve, and pauses during boss fights or respawning.
- Equipment enhancement from +0 to +20, item details with next-level bonuses, and total hero stat comparisons before equipping.
- Two saved equipment sets, FARM and BOSS, with full ATK/HP/crit previews, immediate saving, current enhancement levels, and one-click switching that preserves HP percentage.
- Every weapon has Common, Rare, Epic, Legendary, and Mythic qualities with shared visuals, independent ownership and enhancement, quality previews, and inventory filters.
- Equipment search matches names, categories, slots and qualities as you type, combines with both inventory filters, shows matching counts and empty-result guidance, and resets all filters with one click.
- Adding weapon sprites expands the collection automatically while preserving existing item IDs and save progress.
- Autosave, backup saves, offline rewards, and respawning.
- Offline gold pays 60% of estimated sustainable farm income for up to 12 hours. The estimate includes current stage and regional enemies, total equipment/training stats, crit, selected Auto skills and trained levels, deployed companions, healing and damage reduction; manual-only skills do not earn passive damage credit. The popup shows the credited time, and the F1 balance overlay separates actual farm income from the estimated offline rate.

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
- `Tools/GenerateExpeditionScenery.py`: regenerates the eight Ashen Badlands and Sunken Ruins layers; requires Pillow.
- `Tools/GenerateCombatAudio.py`: regenerates nine compact sound cues from the imported Epic Toon pack and an original 24-second ambient loop; uses the Python standard library.

## Validation

Run validation in **a project copy with a distinct `productName`** to keep test data separate from player progress. Copy the C# files from `Tests/Editor` into the copy's `Assets/Editor` folder, then run Unity in batch mode using the entry points listed in [GAMEPLAY.md](GAMEPLAY.md).

On Windows, use the following command with the path to an existing validation copy. The script synchronizes assets, prepares the scene, runs twenty-four validation suites, and adds a build when `-Build` is supplied:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tests\Editor\RunGameplayChecks.ps1 -ValidationRoot 'D:\UnityValidation\Minimal' -Build
```

The twenty-five validation steps cover companion recruitment, bulk training and formation synergies, boss traits and regional ground effects, five-region transitions and enemy variants, shared gold rewards and build-aware offline income, real farm/boss pacing at stages 10/30/50, audio clip data and saved settings, goal and Journey rewards, defeat recovery and retreats, automatic training, milestone boss loot, normal and perfect boss dodging, saved equipment sets, skill training and individual Auto preferences, equipment enhancement and save migration, weapon qualities and automatic catalogue expansion, equipment search and combined filters, **600 seconds of simulated play**, **1080×1920** screenshots, and a **Windows x64** build.

Unity caches, logs, builds, captures, and machine-specific settings are excluded by `.gitignore`. Unity regenerates its caches when the project opens.
