# SaS1Resalter

Note: AI was used for writing some of the code in this mod

Loader for Salt and Sanctuary catalog, shop and asset overrides written by the Resalinated
editor.

This mod is part of the Salt and Sacrifice mod port for Salt and Sanctuary. It requires
[SaltedBepInEx](https://github.com/xamionex/SaltedBepInEx).

## What it does

The game reads its data from `loot`, `monsters`, `dialog`, `texturesheet` and `character`
folders. SaS1Resalter looks for a matching override under:

    BepInEx/config/amione.SaS1Resalter/

If an override is missing, the original game file is used. Game files are never replaced.

- Loot, monster, dialog, texture sheet, character and skill tree overrides use the same
  relative paths: `skilltree/data/classic/skilltree.zsx` and
  `skilltree/data/enhanced/skilltree.zsx`.
- `skilltree_ext.json` stores per-node max level overrides and per-rank skill affixes keyed by
  node name or `name@index` for duplicate names. A `name@index` key targets one node and wins
  over a plain name key. Max level overrides (including the extended Vitality and Luck max of 5)
  are applied to the loaded tree; per-rank affixes are validated and cached for the affix engine.
- Extended skill node types 33 (Vitality) and 34 (Luck) update runtime stats without changing
  the save format. 4 starting class skills and 6 creed item slots are not stored because the
  save has 2 class unlock slots and 4 creed unlock rows per creed.
- `rules/charclass.json` overrides the 8 starting classes and can append `custom_classes`
  (localized titles, armor, two loadouts, 6 consumable and incantation slots, 4 rings, two
  starting skills and starting level). The loader applies it after `ClassCatalog.Init`, keeps
  vanilla classes when the file is missing or invalid, reloads it from the main menu, and
  extends the SelectClass menu for custom entries.
- `upgrade_rules.txt` overrides per-level upgrade materials, counts and salt costs. Rules can
  have any number of levels; the level count sets the item's maximum upgrade rank. The loader
  also supports item names above +VII and patches the upgrade compare preview.
- `rules/lootupgrades.json` defines named upgrade groups with arbitrary material levels and an
  optional item list. Groups are used for items without explicit `upgrade_rules.txt` entries.
- `rules/creeditems.json` overrides creed `altMonsterStr` and the four save-safe consumable
  slots per creed after `Creeds.Init`.
- `rules/letterscaling.json` overrides the stat scaling letter thresholds shown in item
  tooltips. Missing entries keep the vanilla thresholds.
- `ValueExpr.cs` implements the shared Desalinated value expression parser and evaluator used
  by both loaders and verified against the shared JSON fixture.
- `rules/texturelist.json` and `textures/<file>.png` register custom textures at startup.
  Entries with `sprite_reference` clone that vanilla sheet's sprite cells and type and add the
  new texture name to the game texture dictionary before loot and monster catalogs load, so
  weapons, armor, shields, monsters and scripts can draw custom PNG textures. Entries without
  `sprite_reference` stay script-VFX textures.
- `textures/<name>.png` overrides a texture by name.
- `textures/custom_items.png` provides icons for custom items. It is a 32-column atlas of 128
  pixel cells.
- `spell_defs.json` and `spell_scripts.json` bind custom or edited spells to scripts. The cast
  hook runs `CharTrigSpells.TryTrigs` script events and keeps the vanilla path for unbound spells.
  Cast scripts run `cast` synchronously, schedule `tick` and `expire` while the caster is alive,
  and run `hit` once per cast and enemy when a cast-owned projectile, effect or direct damage
  command hits an enemy (`hit_target()` returns that enemy id). Invalid files are logged and the
  previous valid data is kept.
- PNG overrides and the custom atlas use the managed PNG decoder with premultiplied alpha, so
  semi-transparent edges match the vanilla sprite batches.
- The texture hook is a postfix on FNA `Texture2DReader.Read`. The vanilla read consumes the XNB
  stream first; the override then replaces the result and disposes the vanilla texture. A missing
  or invalid PNG falls back to the vanilla texture.

## Install

1. Install SaltedBepInEx and check that the game starts through `run_bepinex.sh`.
2. Copy `amione.SaS1Resalter.dll` into `BepInEx/plugins/SaS1Resalter/`.
3. Apply a preset in Resalinated, then start the game.

## Hot reload

- Loot, monster, dialog and skill tree overrides reload when the game reaches the main menu.
- A failed catalog parse restores the previous catalog instead of leaving an empty one.
- Upgrade rules reload immediately.
- `rules/creeditems.json`, `rules/letterscaling.json` and `rules/lootupgrades.json` reload at the
  main menu.
- Applying overrides while a save is loaded is not supported. Return to the main menu or restart.

## Build

    dotnet build -c Release

The release is written to `SaS1Resalter.zip`.

## Credits

- [Salt and Sanctuary: Desalinated](https://www.nexusmods.com/saltandsanctuary/mods/9) by
  ZephyrusGreene for the data format, affix and action effect reference, and the recompiled
  tools that informed this loader.
- Jamezila (Ska Studios) for sharing the original Skill Tree Editor, Character Animator and Map
  Editor tools used as reference.
