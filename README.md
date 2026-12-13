# Kula's FFXI Scythe Animations

A Dalamud plugin for FINAL FANTASY XIV that keeps Reaper scythes open while they are sheathed, the way scythes are carried in FINAL FANTASY XI.

- The blade stays unfolded on your back, and no longer folds or unfolds when you sheathe or draw
- Works for every Reaper scythe, found automatically from the game's own data
- One checkbox (or `/kulascythe off`) puts everything back
- No game files are changed

Open it in game with `/kulascythe`.

## Requirements

- [Penumbra](https://github.com/xivdev/Penumbra). The plugin hands its changes to Penumbra; it does nothing without it.

## Install

1. In game, type `/xlsettings` and open **Experimental**.
2. Under **Custom Plugin Repositories**, add this link, tick **Enabled**, and save:

   ```
   https://raw.githubusercontent.com/KulaVermillion/KulasFFXIScytheAnimations/main/repo.json
   ```

3. Type `/xlplugins`, search for **Kula's FFXI Scythe Animations**, and install it.

## Use

- `/kulascythe` opens the settings window.
- `/kulascythe on` and `/kulascythe off` switch it without opening the window.
- `/kulascythe reapply` rebuilds the patched files, for example after a game patch.

Your character is redrawn when you switch it on or off. If a scythe does not change straight away, change zones.

If one scythe still folds, find its `w####` number in Penumbra's On-Screen tab and add it under **Extra weapon IDs**.

## How it works

Each scythe has a small animation file with four entries: unfold on draw, fold on sheathe, the drawn pose (blade open) and the sheathed pose (blade folded). Each entry says which stored animation it plays. The plugin makes a copy of the file in which the sheathed pose, the sheathe and (optionally) the draw all play the open pose instead. No animation data is converted or re-encoded.

The copies are kept in the plugin's own settings folder and applied through Penumbra as a temporary mod. Switching the plugin off, or closing the game, removes them.

## What's new

See the [changelog](CHANGELOG.md). The newest entry also shows in the plugin installer.

## Credits

- [Penumbra](https://github.com/xivdev/Penumbra) and its API, by Ottermandias and contributors, apply the changes.
- The animation file layout was checked against [VFXEditor](https://github.com/0ceal0t/Dalamud-VFXEditor).

This is an unofficial third-party plugin. FINAL FANTASY XIV and FINAL FANTASY XI are registered trademarks of Square Enix Holdings Co., Ltd.
