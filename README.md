# MinerBuilder

A block mining and building game. Unity **6000.7.1f1**, URP.

Open the folder in Unity Hub, open `Assets/Scenes/Game.unity`, press Play.

| Input | Action |
|---|---|
| WASD, Shift, Space | Move, sprint, jump |
| Hold left mouse | Mine |
| Right mouse | Place, open a chest, machine or sorting pipe, or switch a pipe's end |
| 1-9 or scroll | Pick a hotbar slot |
| E | Make things |
| C | Take out or put away the chisel |
| R | Change the chisel's size |
| F | Change how blocks look |
| Esc | Pause, save and switch worlds |

## Voxels

Every block is made of 16x16x16 voxels, one per texture pixel. With the chisel out, left mouse cuts voxels and right mouse adds voxels of the block in your hand. It works on cubes 1, 2, 4 or 8 voxels wide.

Cut voxels go into your hotbar, and 4,096 of them make a whole block again. The yellow bar under a slot shows how close you are to the next one. You walk up anything half a block high or lower without jumping.

## Chests

Press E to make a chest from 4 logs. Place it and right-click it to open it. It has 27 slots.

- Click a pile to move it to the other side. Right-click to move one block. Drag to put a pile in a certain slot.
- Hold Shift to place a block against a chest, a machine, a sorting pipe or a pipe's end instead of using it.
- Mining a chest takes everything in it along, so it only works if you have room for all of it.
- Chests can't be chiselled.

## Pipes

Press E to make 4 pipes from 1 stone. Pipes join up with every pipe and chest next to them.

1. Lay pipes from one chest to another.
2. Right-click the pipe's end at the first chest. It turns into a big coloured ring and starts taking items out.

- Each ring takes out two blocks a second, and items go to the nearest chest with room.
- Nothing is taken out unless there is room for it somewhere on the line.
- If a chest disappears while items are on their way to it, they look for another one or wait in the pipe.
- Mining a pipe gives you what was in it. Pipes can't be chiselled.

### Sorting pipes

Press E to make 4 sorting pipes from 1 iron. Right-click the box in the middle of one to choose up to 9 kinds of items. Only those can go in. With an empty list it works like a normal pipe.

- **Sort into chests:** put a sorting pipe on the branch to each chest. Listed items go there first, even if another chest is nearer.
- **Leftovers:** a chest on the line without a sorting pipe gets everything else. It also gets listed items when their own chest is full.
- **Take only some items out:** put a sorting pipe right at the chest and switch its end to take items out.

## Machines

| Machine | Costs | Turns |
|---|---|---|
| Furnace | 8 stone | Iron ore or crushed iron into iron, dirt into brick |
| Crusher | 4 iron | Iron ore into 2 crushed iron, stone into sand |

Both burn logs or coal ore. A coal ore lasts four times as long as a log. Right-click a machine to open it.

- Pipes bring a machine only what it can use and take only what it has made. Fuel goes to the fuel slot by itself.
- Use separate pipe lines for what goes in and what comes out.
- Crush iron ore first and then smelt it to get twice the iron.
- Pipes stop at 16 blocks in a slot, so the next machine on the line gets some too.
- Mining a machine gives you what was in it. Fuel that is already burning is lost.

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

**Add a block that holds items:** also pass `slots:` in its `Define` line. Opening, saving, mining and pipes then work like with a chest.

**Add something to make by hand:** add a line to `Recipe.All`.

**Add something a machine makes:** add a line to `Process.All`.

**Add a machine:** pass `isMachine: true` in its `Define` line, then add its lines to `Process.All`.

**Add a fuel:** pass `burns:` with the seconds it lasts in its `Define` line.

**Add a built-in style:** add its name to `BlockLooks.Styles` and a folder with the same file names.

## Where later features plug in

- **Power or bigger machines:** `VoxelWorld.Tick` runs everything that works by itself, and `Machine.Burn` is where fuel is used.
