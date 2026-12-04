# Automatic weapon sources

Place single-sprite weapon images in a category subfolder:

`sword`, `axe`, `bow`, `crossbow`, `wand`, `staff`, `spear`, `blunt`, `gun`, `fishing`, or `pickaxe`.

The editor imports these images as sprites (100 pixels per unit), creates a stable weapon family, and generates Common, Rare, Epic, Legendary, and Mythic definitions. The five qualities share one visual template and texture. Quality definitions are subassets of the family file, so each image needs only one equipment `.asset` file.

Crossbows require both `Name.png` and `Name_Down.png`; the two facing parts and existing line sprites stay linked. Bow and crossbow support parts use the character's existing animation hierarchy. A missing crossbow part reports a warning and waits until the matching image is available.

Weapon sprites added to the bundled character pack's existing primary weapon folders are also discovered. Existing item IDs, quality, stat tuning, asset GUIDs, and save progress are retained. New IDs use the sprite's asset GUID and local file ID, so renaming, moving, or reordering a sprite preserves its item identity as long as its `.meta` file is retained.

Use **Berserk Idle > Rebuild Equipment Collection** for a manual rebuild. Batch validation invokes the same builder explicitly. Authored `EquipmentDataSO` templates placed under `Assets/_Project/Data/Equipment` are also included automatically when they have a unique item ID and a sprite.

Quality and enhancement are independent: each quality has its own owned copies and +0 to +20 enhancement level. Removed sources leave their existing item definitions in the catalogue to preserve saved ownership; restore a missing image or deliberately migrate its saved IDs before removing those definitions.
