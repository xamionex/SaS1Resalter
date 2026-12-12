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

- Loot, monster, dialog, texture sheet and character overrides use the same relative paths.
- `upgrade_rules.txt` overrides per-level upgrade materials, counts and salt costs.
- `textures/<name>.png` overrides a texture by name.
- `textures/custom_items.png` provides icons for custom items. It is a 32-column atlas of 128
  pixel cells.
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

- Loot, monster and dialog overrides reload when the game reaches the main menu.
- A failed catalog parse restores the previous catalog instead of leaving an empty one.
- Upgrade rules reload immediately.
- Applying overrides while a save is loaded is not supported. Return to the main menu or restart.

## Build

    dotnet build -c Release

The release is written to `SaS1Resalter.zip`.
