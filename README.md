# MinerBuilder

A block mining and building game. Unity **6000.7.1f1**, URP.

Open the folder in Unity Hub, open `Assets/Scenes/Game.unity`, press Play.

| Input | Action |
|---|---|
| WASD, Shift, Space | Move, sprint, jump |
| Hold left mouse | Mine |
| Right mouse | Place |
| 1-9 or scroll | Pick a hotbar slot |
| C | Take out or put away the chisel |
| R | Change the chisel's size |
| F | Change how blocks look |
| Esc | Pause, save and switch worlds |

## Voxels

Every block is made of 16x16x16 voxels, one per texture pixel. With the chisel out, left mouse cuts voxels and right mouse adds voxels of the block in your hand. It works on cubes 1, 2, 4 or 8 voxels wide.

Cut voxels go into your hotbar, and 4,096 of them make a whole block again. The yellow bar under a slot shows how close you are to the next one. You walk up anything half a block high or lower without jumping.

## Block looks

Aim at a block and press F. Pick a look, then use it on just that block (or every voxel of that kind in it), every block of that kind, the ones you place next, or the whole world. **Draw my own from this** opens a pixel editor.

Your looks are saved as PNGs in `Looks/<block name>` inside Unity's [persistent data folder](https://docs.unity3d.com/ScriptReference/Application-persistentDataPath.html). You can also put your own there: 48x16 (top, side, bottom from left to right) or 16x16 for every face. To delete a look, delete its file. Changes there show up the next time you press Play.

## Worlds

The world saves itself every 15 seconds, when you pause and when you quit. Press Esc to start a new world or open another one.

Each world is a folder in `Worlds`, next to `Looks`. Copy it to back it up, rename it to rename the world, or delete it to delete the world. Do that while the game is closed.

Saves refer to blocks and looks by name. If you rename a block in `Blocks.cs`, saved blocks with the old name load as air.

## Layout

- `Assets/Scripts/Core`: world data, terrain, meshing, collision, inventory. No scene objects, covered by `Assets/Tests`.
- `Assets/Scripts/Game`: the components in the scene (world, player, mining and placing, HUD).
- `Assets/Resources/Blocks`: one folder per built-in style, each with one 16x16 PNG per block texture.

**Add a block:** add an id and a `Define` line in `Blocks.cs`, then add its PNG to every style folder with Read/Write enabled and compression off.

**Add a built-in style:** add its name to `BlockLooks.Styles` and a folder with the same file names.

## Where later features plug in

- **Chests, machines, pipes:** `Inventory` isn't tied to the player, and `VoxelWorld.BlockChanged` reports every edit.
